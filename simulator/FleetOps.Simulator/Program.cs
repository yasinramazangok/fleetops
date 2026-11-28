using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

// Step S4: fly every seeded drone through its flight cycle, staggered, and send their telemetry
// concurrently on a fixed interval until Ctrl+C. One drone joins late (see LateJoinSerial).
// Talks to the backend over HTTP only, like a field gateway (api-contract.md §1).

// Copy of the drones in DevelopmentSeeder (serial, home point); the simulator must not reference
// backend code, so keep this in sync by hand.
(string Serial, double HomeLatitude, double HomeLongitude)[] drones =
[
    ("FO-UAV-0001", 36.9000, 34.9000),
    ("FO-UAV-0002", 36.9000, 34.9040),
    ("FO-UAV-0003", 36.9035, 34.9000),
    ("FO-UAV-0004", 36.9035, 34.9040),
    ("FO-UAV-0005", 36.9070, 34.9020),
];

const int StaggerSeconds = 25; // extra initial idle per drone index, so the drones are in different phases
// This drone sends nothing until the delay has passed, then starts its normal cycle:
// it demonstrates a newly registered drone coming online (no state until its first message).
const string LateJoinSerial = "FO-UAV-0005";
const int LateJoinDelaySeconds = 120;
const int DefaultIntervalMs = 2000;
const int MinimumIntervalMs = 200;

var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL");
var gatewayKey = Environment.GetEnvironmentVariable("GATEWAY_KEY");
var intervalSetting = Environment.GetEnvironmentVariable("SIM_INTERVAL_MS");

var problems = new List<string>();
Uri? baseUri = null;
var intervalMs = DefaultIntervalMs;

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

using var http = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };
using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));

var startedAt = DateTimeOffset.UtcNow;
var lateJoinAt = startedAt.AddSeconds(LateJoinDelaySeconds);
var simulations = drones
    .Select((drone, index) =>
    {
        // A late joiner's clock starts when it joins, so it begins Idle at home with no extra stagger.
        var isLate = drone.Serial == LateJoinSerial;
        var joinsAt = isLate ? lateJoinAt : startedAt;
        var stagger = isLate ? TimeSpan.Zero : TimeSpan.FromSeconds(index * StaggerSeconds);
        var simulation = new DroneSimulation(drone.Serial, drone.HomeLatitude, drone.HomeLongitude, joinsAt, stagger);
        return (Simulation: simulation, JoinsAt: joinsAt);
    })
    .ToArray();

var onTimeCount = simulations.Count(s => s.JoinsAt == startedAt);
Console.WriteLine(
    $"Sending {onTimeCount} drones every {intervalMs} ms to {new Uri(baseUri, "api/telemetry")}; "
    + $"{LateJoinSerial} joins after {LateJoinDelaySeconds} s. Ctrl+C to stop.");

try
{
    do
    {
        // Next() runs before each send starts, so no simulation is touched concurrently.
        // SendOnceAsync handles its own network errors, so one drone's failure does not affect the others.
        var now = DateTimeOffset.UtcNow;
        await Task.WhenAll(simulations
            .Where(s => now >= s.JoinsAt)
            .Select(s => SendOnceAsync(http, gatewayKey, s.Simulation.Next(now), cts.Token)));
    }
    while (await timer.WaitForNextTickAsync(cts.Token));
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
}

Console.WriteLine("stopped");
return 0;

static async Task SendOnceAsync(HttpClient http, string gatewayKey, TelemetryMessage message, CancellationToken ct)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "api/telemetry")
    {
        Content = JsonContent.Create(message, options: JsonSerializerOptions.Web),
    };
    request.Headers.Add("X-Gateway-Key", gatewayKey);

    try
    {
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        var detail = response.IsSuccessStatusCode
            ? ReadStringProperty(body, "result") ?? "(unexpected body)"
            : ReadStringProperty(body, "title") ?? response.ReasonPhrase ?? "(no reason)";

        Console.WriteLine($"{Now()} {message.SerialNumber} {message.Status} {(int)response.StatusCode} {detail}");
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        Console.Error.WriteLine($"{Now()} {message.SerialNumber} {message.Status} error: {ex.Message}");
    }
}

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

static string Now() => DateTimeOffset.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
