using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;

// Fly every seeded drone through its flight cycle (see Fleet), let ScenarioDirector decide what each tick
// sends, and send it on a fixed interval until Ctrl+C. This file only executes those decisions.
// Talks to the backend over HTTP only, like a field gateway (api-contract.md §1).

const int DefaultIntervalMs = 2000;
const int MinimumIntervalMs = 200;
const int DefaultSeed = 20261129;

var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL");
var gatewayKey = Environment.GetEnvironmentVariable("GATEWAY_KEY");
var intervalSetting = Environment.GetEnvironmentVariable("SIM_INTERVAL_MS");
var seedSetting = Environment.GetEnvironmentVariable("SIM_SEED");
var scenariosSetting = Environment.GetEnvironmentVariable("SIM_SCENARIOS");

var problems = new List<string>();
Uri? baseUri = null;
var intervalMs = DefaultIntervalMs;
var seed = DefaultSeed;
var scenariosEnabled = true;

if (string.IsNullOrWhiteSpace(apiBaseUrl))
{
    problems.Add("API_BASE_URL is not set.");
}
else if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out baseUri)
    || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
{
    problems.Add("API_BASE_URL must be an absolute http or https URL.");
}

if (string.IsNullOrWhiteSpace(gatewayKey))
{
    problems.Add("GATEWAY_KEY is not set.");
}

if (!string.IsNullOrWhiteSpace(intervalSetting)
    && (!int.TryParse(intervalSetting, NumberStyles.None, CultureInfo.InvariantCulture, out intervalMs)
        || intervalMs < MinimumIntervalMs))
{
    problems.Add($"SIM_INTERVAL_MS must be a whole number of milliseconds, at least {MinimumIntervalMs}.");
}

if (!string.IsNullOrWhiteSpace(seedSetting)
    && !int.TryParse(seedSetting, NumberStyles.None, CultureInfo.InvariantCulture, out seed))
{
    problems.Add("SIM_SEED must be a non-negative whole number.");
}

if (!string.IsNullOrWhiteSpace(scenariosSetting))
{
    if (string.Equals(scenariosSetting, "off", StringComparison.OrdinalIgnoreCase))
    {
        scenariosEnabled = false;
    }
    else if (!string.Equals(scenariosSetting, "on", StringComparison.OrdinalIgnoreCase))
    {
        problems.Add("SIM_SCENARIOS must be 'on' or 'off'.");
    }
}

if (problems.Count > 0 || baseUri is null || gatewayKey is null)
{
    foreach (var problem in problems)
    {
        Console.Error.WriteLine($"Configuration error: {problem}");
    }

    return 1;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the loop finish instead of killing the process
    cts.Cancel();
};

// `docker stop` sends SIGTERM: stop the same way as on Ctrl+C.
using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
{
    context.Cancel = true;
    cts.Cancel();
});

using var http = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };
using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));

var startedAt = DateTimeOffset.UtcNow;
var fleet = Fleet.Create(startedAt, scenariosEnabled);
var director = new ScenarioDirector(
    seed, scenariosEnabled, startedAt, fleet.Select(d => (d.Simulation.SerialNumber, d.JoinsAt)).ToArray());

// Each drone's sends run on their own, so one drone's retries never hold up the others.
var sending = fleet.Select(_ => Task.CompletedTask).ToArray();

var onTimeCount = fleet.Count(d => d.JoinsAt == startedAt);
Console.WriteLine(
    $"Sending {onTimeCount} drones every {intervalMs} ms to {new Uri(baseUri, "api/telemetry")}; "
    + $"{Fleet.LateJoinSerial} joins after {Fleet.LateJoinDelaySeconds} s. "
    + $"Scenarios {(scenariosEnabled ? $"on (seed {seed})" : "off")}. Ctrl+C to stop.");

try
{
    do
    {
        // All decisions are made here, on the loop, in fleet order: the simulations and the director are
        // never touched concurrently, and the same seed gives the same decisions.
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < fleet.Length; i++)
        {
            var (simulation, joinsAt) = fleet[i];
            if (now < joinsAt)
            {
                continue;
            }

            var message = simulation.Next(now);
            var plan = director.Plan(message, now);

            if (simulation.StartedLowBatteryReturn)
            {
                Console.WriteLine($"{Now()} {simulation.SerialNumber} [low battery → return] {message.BatteryPct} %");
            }

            if (plan.Event is not null)
            {
                Console.WriteLine($"{Now()} {simulation.SerialNumber} {plan.Event}");
            }

            if (plan.Sends.Count == 0)
            {
                continue;
            }

            if (!sending[i].IsCompleted)
            {
                Console.Error.WriteLine($"{Now()} {simulation.SerialNumber} skipped (previous send still running)");
                continue;
            }

            sending[i] = SendInOrderAsync(http, gatewayKey, plan.Sends, cts.Token);
        }
    }
    while (await timer.WaitForNextTickAsync(cts.Token));
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
}

await Task.WhenAll(sending);
Console.WriteLine("stopped");
return 0;

// One after the other: a late or duplicate message must reach the backend after the message before it.
static async Task SendInOrderAsync(HttpClient http, string gatewayKey, IReadOnlyList<Outgoing> sends, CancellationToken ct)
{
    try
    {
        foreach (var outgoing in sends)
        {
            await SendWithRetryAsync(http, gatewayKey, outgoing, ct);
        }
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
    }
}

// Every attempt sends the same message (same messageId); RetryPolicy decides whether to try again.
static async Task SendWithRetryAsync(HttpClient http, string gatewayKey, Outgoing outgoing, CancellationToken ct)
{
    var message = outgoing.Message;
    var tag = outgoing.Tag is null ? "" : $" {outgoing.Tag}";

    for (var retries = 0; ; retries++)
    {
        HttpStatusCode? status = null;
        string failure;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/telemetry")
            {
                Content = JsonContent.Create(message, options: JsonSerializerOptions.Web),
            };
            request.Headers.Add("X-Gateway-Key", gatewayKey);

            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            status = response.StatusCode;

            var detail = response.IsSuccessStatusCode
                ? ReadStringProperty(body, "result") ?? "(unexpected body)"
                : ReadStringProperty(body, "title") ?? response.ReasonPhrase ?? "(no reason)";

            if (response.IsSuccessStatusCode || RetryPolicy.DelayBeforeRetry(retries, status) is null)
            {
                Console.WriteLine($"{Now()} {message.SerialNumber} {message.Status} {(int)status} {detail}{tag}");
                return;
            }

            failure = $"{(int)status} {detail}";
        }
        catch (HttpRequestException ex)
        {
            failure = ex.Message;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            failure = "timeout";
        }

        var delay = RetryPolicy.DelayBeforeRetry(retries, status);
        if (delay is null)
        {
            Console.Error.WriteLine(
                $"{Now()} {message.SerialNumber} {message.Status} error: {failure}{tag} (gave up after {retries} retries)");
            return;
        }

        Console.Error.WriteLine(
            $"{Now()} {message.SerialNumber} retry {retries + 1}/{RetryPolicy.MaxRetries} "
            + $"in {delay.Value.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s: {failure}{tag}");
        await Task.Delay(delay.Value, ct);
    }
}

// A top-level string property of a JSON response body, for the log line; null if absent or not JSON.
static string? ReadStringProperty(string json, string name)
{
    try
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }
    catch (JsonException)
    {
        return null;
    }
}

// UTC wall-clock time for the start of each output line.
static string Now() => DateTimeOffset.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
