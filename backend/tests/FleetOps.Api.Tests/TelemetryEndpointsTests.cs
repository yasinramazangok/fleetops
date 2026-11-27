using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Tests;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class TelemetryEndpointsTests(PostgresApiFixture fixture)
{
    private const string Endpoint = "/api/telemetry";

    private string GatewayKey =>
        fixture.Factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value.Key;

    [Fact]
    public async Task Missing_gateway_key_returns_401()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();

        var response = await client.PostAsJsonAsync(Endpoint, ValidMessage(drone.SerialNumber));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
    }

    [Fact]
    public async Task Wrong_gateway_key_returns_401()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();

        var response = await SendAsync(client, ValidMessage(drone.SerialNumber), "wrong-gateway-key");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
    }

    [Fact]
    public async Task Invalid_battery_returns_400_with_field_error()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();

        var response = await SendAsync(client, ValidMessage(drone.SerialNumber) with { BatteryPct = 150 }, GatewayKey);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("batteryPct", out _));
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
    }

    [Fact]
    public async Task Unknown_serial_number_returns_422()
    {
        using var client = fixture.Factory.CreateClient();

        var response = await SendAsync(client, ValidMessage($"UNKNOWN-{Guid.NewGuid():N}"), GatewayKey);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Valid_message_is_accepted_and_stored_once()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var message = ValidMessage(drone.SerialNumber);

        var response = await SendAsync(client, message, GatewayKey);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("accepted", await ResultAsync(response));
        Assert.Equal(1, await CountRecordsAsync(drone.Id, message.MessageId));
    }

    [Fact]
    public async Task Same_message_id_again_is_duplicate_and_not_stored_twice()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var message = ValidMessage(drone.SerialNumber);

        var first = await SendAsync(client, message, GatewayKey);
        var second = await SendAsync(client, message, GatewayKey);

        Assert.Equal("accepted", await ResultAsync(first));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("duplicate", await ResultAsync(second));
        Assert.Equal(1, await CountRecordsAsync(drone.Id, message.MessageId));
    }

    [Fact]
    public async Task First_message_creates_state_with_version_1()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var message = ValidMessage(drone.SerialNumber, BaseTime());

        var response = await SendAsync(client, message, GatewayKey);

        Assert.Equal("accepted", await ResultAsync(response));
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(1, state.Version);
        Assert.Equal(ConnectivityStatus.Online, state.ConnectivityStatus);
        AssertStateMatches(message, state);
        Assert.Null(state.CurrentFlightId);
    }

    [Fact]
    public async Task Newer_message_updates_state_and_increments_version()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var t0 = BaseTime();
        var first = ValidMessage(drone.SerialNumber, t0);
        var second = ValidMessage(drone.SerialNumber, t0.AddSeconds(2)) with
        {
            Latitude = 36.9105,
            Longitude = 34.9108,
            AltitudeM = 55,
            SpeedMps = 10.1,
            HeadingDeg = 90,
            BatteryPct = 79,
            Status = "Returning",
        };

        await SendAsync(client, first, GatewayKey);
        var response = await SendAsync(client, second, GatewayKey);

        Assert.Equal("accepted", await ResultAsync(response));
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(2, state.Version);
        AssertStateMatches(second, state);
    }

    [Fact]
    public async Task Older_message_after_newer_is_out_of_order_and_state_unchanged()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var t0 = BaseTime();
        var newer = ValidMessage(drone.SerialNumber, t0.AddSeconds(2));
        var older = ValidMessage(drone.SerialNumber, t0) with { BatteryPct = 95, Status = "TakingOff" };

        await SendAsync(client, newer, GatewayKey);
        var before = await GetStateAsync(drone.Id);
        var response = await SendAsync(client, older, GatewayKey);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("outOfOrder", await ResultAsync(response));
        Assert.Equal(2, await CountRecordsAsync(drone.Id));
        var after = await GetStateAsync(drone.Id);
        Assert.NotNull(before);
        Assert.NotNull(after);
        Assert.Equal(1, after.Version);
        AssertStateMatches(newer, after);
        Assert.Equal(before.LastReceivedAt, after.LastReceivedAt);
    }

    [Fact]
    public async Task Duplicate_of_latest_message_leaves_version_unchanged()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await CreateDroneAsync();
        var t0 = BaseTime();
        var latest = ValidMessage(drone.SerialNumber, t0.AddSeconds(2));

        await SendAsync(client, ValidMessage(drone.SerialNumber, t0), GatewayKey);
        await SendAsync(client, latest, GatewayKey);
        var response = await SendAsync(client, latest, GatewayKey);

        Assert.Equal("duplicate", await ResultAsync(response));
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(2, state.Version);
        AssertStateMatches(latest, state);
    }

    /// <summary>Whole seconds in the past, so values survive the timestamptz (microsecond) round trip exactly.</summary>
    private static DateTimeOffset BaseTime()
    {
        var now = DateTimeOffset.UtcNow.AddSeconds(-10);
        return new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
    }

    private static void AssertStateMatches(TelemetryMessage message, DroneState state)
    {
        Assert.Equal(message.Latitude, state.Latitude);
        Assert.Equal(message.Longitude, state.Longitude);
        Assert.Equal(message.AltitudeM, state.AltitudeM);
        Assert.Equal(message.SpeedMps, state.SpeedMps);
        Assert.Equal(message.HeadingDeg, state.HeadingDeg);
        Assert.Equal(message.BatteryPct, state.BatteryPct);
        Assert.Equal(message.Status, state.OperationalStatus.ToString());
        Assert.Equal(message.RecordedAt, state.LastTelemetryAt);
    }

    private static TelemetryMessage ValidMessage(string serialNumber, DateTimeOffset? recordedAt = null) => new(
        MessageId: Guid.NewGuid(),
        SerialNumber: serialNumber,
        RecordedAt: recordedAt ?? DateTimeOffset.UtcNow,
        Latitude: 36.9005,
        Longitude: 34.9008,
        AltitudeM: 42.5,
        SpeedMps: 8.3,
        HeadingDeg: 270,
        BatteryPct: 81,
        Status: "InFlight");

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, TelemetryMessage message, string gatewayKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = JsonContent.Create(message) };
        request.Headers.Add(TelemetryEndpoints.GatewayKeyHeader, gatewayKey);
        return client.SendAsync(request);
    }

    private static async Task<string?> ResultAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("result").GetString();
    }

    private async Task<Drone> CreateDroneAsync()
    {
        var drone = new Drone
        {
            Id = Guid.CreateVersion7(),
            SerialNumber = $"TEST-{Guid.NewGuid():N}",
            Name = "Test UAV",
            Model = "Test Model",
            HomeLatitude = 36.9,
            HomeLongitude = 34.9,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Drones.Add(drone);
        await db.SaveChangesAsync();
        return drone;
    }

    private async Task<DroneState?> GetStateAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.DroneStates.AsNoTracking().FirstOrDefaultAsync(s => s.DroneId == droneId);
    }

    private async Task<int> CountRecordsAsync(Guid droneId, Guid? messageId = null)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TelemetryRecords
            .CountAsync(t => t.DroneId == droneId && (messageId == null || t.MessageId == messageId));
    }
}
