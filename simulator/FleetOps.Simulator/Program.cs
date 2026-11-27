using System.Net.Http.Json;
using System.Text.Json;

// Step S1: send one telemetry message for FO-UAV-0001 and print the response.
// Talks to the backend over HTTP only, like a field gateway (api-contract.md §1).

var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL");
var gatewayKey = Environment.GetEnvironmentVariable("GATEWAY_KEY");

var problems = new List<string>();
Uri? baseUri = null;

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

if (problems.Count > 0 || baseUri is null || gatewayKey is null)
{
    foreach (var problem in problems)
    {
        Console.Error.WriteLine($"Configuration error: {problem}");
    }

    return 1;
}

// FO-UAV-0001 home point, matching DevelopmentSeeder.
var message = new TelemetryMessage(
    MessageId: Guid.CreateVersion7(),
    SerialNumber: "FO-UAV-0001",
    RecordedAt: DateTimeOffset.UtcNow,
    Latitude: 36.9000,
    Longitude: 34.9000,
    AltitudeM: 0,
    SpeedMps: 0,
    HeadingDeg: 0,
    BatteryPct: 100,
    Status: "Idle");

using var http = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };
using var request = new HttpRequestMessage(HttpMethod.Post, "api/telemetry")
{
    Content = JsonContent.Create(message, options: new JsonSerializerOptions(JsonSerializerDefaults.Web)),
};
request.Headers.Add("X-Gateway-Key", gatewayKey);

Console.WriteLine($"Sending {message.SerialNumber} {message.Status} messageId={message.MessageId} to {new Uri(baseUri, "api/telemetry")}");

try
{
    using var response = await http.SendAsync(request);
    var body = await response.Content.ReadAsStringAsync();

    Console.WriteLine($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
    Console.WriteLine(body);

    return response.IsSuccessStatusCode ? 0 : 1;
}
catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
{
    Console.Error.WriteLine($"Could not reach API_BASE_URL: {ex.Message}");
    return 1;
}

internal sealed record TelemetryMessage(
    Guid MessageId,
    string SerialNumber,
    DateTimeOffset RecordedAt,
    double Latitude,
    double Longitude,
    double AltitudeM,
    double SpeedMps,
    double HeadingDeg,
    int BatteryPct,
    string Status);
