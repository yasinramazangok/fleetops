using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

// Step S3: fly FO-UAV-0001 through its flight cycle and send its telemetry on a fixed interval until Ctrl+C.
// Talks to the backend over HTTP only, like a field gateway (api-contract.md §1).

const string Serial = "FO-UAV-0001";
const double HomeLatitude = 36.9000; // FO-UAV-0001 home point, matching DevelopmentSeeder.
const double HomeLongitude = 34.9000;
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

var simulation = new DroneSimulation(Serial, HomeLatitude, HomeLongitude, DateTimeOffset.UtcNow);

Console.WriteLine($"Sending {Serial} every {intervalMs} ms to {new Uri(baseUri, "api/telemetry")}. Ctrl+C to stop.");

try
{
    do
    {
        var message = simulation.Next(DateTimeOffset.UtcNow);
        await SendOnceAsync(http, gatewayKey, message, cts.Token);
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
        Content = JsonContent.Create(message, options: new JsonSerializerOptions(JsonSerializerDefaults.Web)),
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
