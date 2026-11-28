using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Tests;

/// <summary>
/// Flights and track points are produced through <c>POST /api/telemetry</c>, so the real ingestion rules
/// (flight boundaries, out-of-order linking) create the data. Each test uses its own users and drones.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class FlightEndpointsTests(PostgresApiFixture fixture)
{
    private static readonly string[] FlightFields = ["id", "droneId", "startedAt", "endedAt", "status"];

    private static readonly string[] TrackPointFields =
        ["recordedAt", "latitude", "longitude", "altitudeM", "speedMps", "batteryPct", "status"];

    // Far enough in the past that every offset used below passes the future-skew check; whole seconds so
    // values round-trip exactly through timestamptz (microsecond precision).
    private readonly DateTimeOffset _t0 = DateTimeOffset.FromUnixTimeSeconds(
        DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds());

    [Theory]
    [InlineData("/api/drones/0194c3a0-0000-7000-8000-000000000001/flights")]
    [InlineData("/api/flights/0194c3a0-0000-7000-8000-000000000001/track")]
    public async Task Request_without_token_returns_401(string url)
    {
        using var client = fixture.Factory.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Flights_are_newest_first_include_in_progress_and_respect_limit()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, drone);
        await SendAsync(drone, _t0, "TakingOff");
        await SendAsync(drone, _t0.AddSeconds(10), "Idle");     // flight A completed
        await SendAsync(drone, _t0.AddSeconds(20), "InFlight");
        await SendAsync(drone, _t0.AddSeconds(30), "Idle");     // flight B completed
        await SendAsync(drone, _t0.AddSeconds(40), "InFlight"); // flight C in progress
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);

        var all = await GetArrayAsync(client, $"/api/drones/{drone.Id}/flights");
        var limited = await GetArrayAsync(client, $"/api/drones/{drone.Id}/flights?limit=2");

        Assert.Equal(3, all.Count);
        Assert.All(all, f => AssertFields(FlightFields, f));
        Assert.All(all, f => Assert.Equal(drone.Id, f.GetProperty("droneId").GetGuid()));
        Assert.Equal(
            [_t0.AddSeconds(40), _t0.AddSeconds(20), _t0],
            all.Select(f => f.GetProperty("startedAt").GetDateTimeOffset()));
        Assert.Equal(["InProgress", "Completed", "Completed"], all.Select(f => f.GetProperty("status").GetString()));
        Assert.Equal(JsonValueKind.Null, all[0].GetProperty("endedAt").ValueKind);
        Assert.Equal(_t0.AddSeconds(30), all[1].GetProperty("endedAt").GetDateTimeOffset());
        Assert.Equal(_t0.AddSeconds(10), all[2].GetProperty("endedAt").GetDateTimeOffset());

        Assert.Equal(all.Take(2).Select(Id), limited.Select(Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Limit_out_of_range_returns_400_with_field_error(int limit)
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        var drone = await fixture.CreateDroneAsync();
        using var client = await fixture.CreateAuthenticatedClientAsync(admin);

        var response = await client.GetAsync($"/api/drones/{drone.Id}/flights?limit={limit}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("limit", out _));
    }

    [Fact]
    public async Task Operator_gets_404_for_flights_and_track_of_unassigned_drone_admin_gets_200()
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        await SendAsync(drone, _t0, "InFlight");
        using var adminClient = await fixture.CreateAuthenticatedClientAsync(admin);
        using var operatorClient = await fixture.CreateAuthenticatedClientAsync(operatorUser);
        var flightId = Id(Assert.Single(await GetArrayAsync(adminClient, $"/api/drones/{drone.Id}/flights")));

        var operatorFlights = await operatorClient.GetAsync($"/api/drones/{drone.Id}/flights");
        var operatorTrack = await operatorClient.GetAsync($"/api/flights/{flightId}/track");
        var adminTrack = await GetArrayAsync(adminClient, $"/api/flights/{flightId}/track");

        Assert.Equal(HttpStatusCode.NotFound, operatorFlights.StatusCode);
        Assert.Equal("application/problem+json", operatorFlights.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, operatorTrack.StatusCode);
        Assert.Equal("application/problem+json", operatorTrack.Content.Headers.ContentType?.MediaType);
        Assert.Single(adminTrack);
    }

    [Fact]
    public async Task Unknown_drone_and_flight_return_same_404_as_not_permitted()
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var notPermitted = await fixture.CreateDroneAsync();
        await SendAsync(notPermitted, _t0, "InFlight");
        using var adminClient = await fixture.CreateAuthenticatedClientAsync(admin);
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);
        var notPermittedFlightId = Id(Assert.Single(
            await GetArrayAsync(adminClient, $"/api/drones/{notPermitted.Id}/flights")));

        await AssertSame404Async(
            await client.GetAsync($"/api/drones/{notPermitted.Id}/flights"),
            await client.GetAsync($"/api/drones/{Guid.CreateVersion7()}/flights"));
        await AssertSame404Async(
            await client.GetAsync($"/api/flights/{notPermittedFlightId}/track"),
            await client.GetAsync($"/api/flights/{Guid.CreateVersion7()}/track"));
    }

    [Fact]
    public async Task Track_is_ordered_by_recordedAt_and_includes_linked_out_of_order_point()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, drone);
        await SendAsync(drone, _t0, "TakingOff");
        await SendAsync(drone, _t0.AddSeconds(10), "InFlight");
        await SendAsync(drone, _t0.AddSeconds(20), "InFlight");
        var lateResult = await SendAsync(drone, _t0.AddSeconds(5), "InFlight", batteryPct: 55);
        await SendAsync(drone, _t0.AddSeconds(30), "Idle");
        await SendAsync(drone, _t0.AddSeconds(40), "TakingOff"); // second flight; must not appear in the first track
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);
        var flights = await GetArrayAsync(client, $"/api/drones/{drone.Id}/flights");
        var firstFlightId = Id(flights.Single(f => f.GetProperty("startedAt").GetDateTimeOffset() == _t0));

        var track = await GetArrayAsync(client, $"/api/flights/{firstFlightId}/track");

        Assert.Equal("outOfOrder", lateResult);
        Assert.All(track, p => AssertFields(TrackPointFields, p));
        Assert.Equal(
            [_t0, _t0.AddSeconds(5), _t0.AddSeconds(10), _t0.AddSeconds(20), _t0.AddSeconds(30)],
            track.Select(p => p.GetProperty("recordedAt").GetDateTimeOffset()));
        Assert.Equal(55, track[1].GetProperty("batteryPct").GetInt32());
        Assert.Equal(
            ["TakingOff", "InFlight", "InFlight", "InFlight", "Idle"],
            track.Select(p => p.GetProperty("status").GetString()));
    }

    private async Task<string?> SendAsync(Drone drone, DateTimeOffset recordedAt, string status, int batteryPct = 80)
    {
        var gatewayKey = fixture.Factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value.Key;
        using var gateway = fixture.Factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/telemetry")
        {
            Content = JsonContent.Create(new TelemetryMessage(
                MessageId: Guid.NewGuid(),
                SerialNumber: drone.SerialNumber,
                RecordedAt: recordedAt,
                Latitude: 36.9005,
                Longitude: 34.9008,
                AltitudeM: status == "Idle" ? 0 : 40,
                SpeedMps: status == "Idle" ? 0 : 8,
                HeadingDeg: 90,
                BatteryPct: batteryPct,
                Status: status)),
        };
        request.Headers.Add(TelemetryEndpoints.GatewayKeyHeader, gatewayKey);

        var response = await gateway.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("result").GetString();
    }

    private static async Task<List<JsonElement>> GetArrayAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        return [.. body.EnumerateArray()];
    }

    private static async Task AssertSame404Async(HttpResponseMessage notPermitted, HttpResponseMessage unknown)
    {
        Assert.Equal(HttpStatusCode.NotFound, notPermitted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("application/problem+json", unknown.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            notPermitted.Content.Headers.ContentType?.MediaType,
            unknown.Content.Headers.ContentType?.MediaType);

        var notPermittedBody = await notPermitted.Content.ReadFromJsonAsync<JsonElement>();
        var unknownBody = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var property in new[] { "status", "title", "type", "detail" })
        {
            Assert.Equal(PropertyText(notPermittedBody, property), PropertyText(unknownBody, property));
        }
    }

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static void AssertFields(string[] expected, JsonElement element) =>
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));

    private static string? PropertyText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : null;
}
