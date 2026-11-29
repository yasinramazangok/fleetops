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

/// <summary>
/// The ingestion rules end to end: gateway key, validation, unknown drone, duplicate, out-of-order, state version
/// and flight open/close.
/// </summary>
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
        var drone = await fixture.CreateDroneAsync();

        var response = await client.PostAsJsonAsync(Endpoint, ValidMessage(drone.SerialNumber));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
    }

    [Fact]
    public async Task Wrong_gateway_key_returns_401()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();

        var response = await SendAsync(client, ValidMessage(drone.SerialNumber), "wrong-gateway-key");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
    }

    /// <summary>ADR-008: a user token is not a gateway credential, so an operator JWT alone is rejected.</summary>
    [Fact]
    public async Task Operator_jwt_without_gateway_key_returns_401()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);
        var drone = await fixture.CreateDroneAsync();

        var response = await client.PostAsJsonAsync(Endpoint, ValidMessage(drone.SerialNumber));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
        Assert.Null(await GetStateAsync(drone.Id));
    }

    /// <summary>ADR-008: the admin role does not grant ingestion either; only the gateway key does.</summary>
    [Fact]
    public async Task Admin_jwt_without_gateway_key_returns_401()
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        using var client = await fixture.CreateAuthenticatedClientAsync(admin);
        var drone = await fixture.CreateDroneAsync();

        var response = await client.PostAsJsonAsync(Endpoint, ValidMessage(drone.SerialNumber));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
        Assert.Null(await GetStateAsync(drone.Id));
    }

    /// <summary>ADR-008: a valid user JWT does not rescue a wrong gateway key.</summary>
    [Fact]
    public async Task User_jwt_with_wrong_gateway_key_returns_401()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);
        var drone = await fixture.CreateDroneAsync();

        var response = await SendAsync(client, ValidMessage(drone.SerialNumber), "wrong-gateway-key");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountRecordsAsync(drone.Id));
        Assert.Null(await GetStateAsync(drone.Id));
    }

    [Fact]
    public async Task Invalid_battery_returns_400_with_field_error()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();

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
        var drone = await fixture.CreateDroneAsync();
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
        var drone = await fixture.CreateDroneAsync();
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
        var drone = await fixture.CreateDroneAsync();
        var message = ValidMessage(drone.SerialNumber, BaseTime());

        var response = await SendAsync(client, message, GatewayKey);

        Assert.Equal("accepted", await ResultAsync(response));
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(1, state.Version);
        Assert.Equal(ConnectivityStatus.Online, state.ConnectivityStatus);
        AssertStateMatches(message, state);
    }

    [Fact]
    public async Task Newer_message_updates_state_and_increments_version()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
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
        var drone = await fixture.CreateDroneAsync();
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
        var drone = await fixture.CreateDroneAsync();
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

    [Fact]
    public async Task First_in_flight_message_opens_flight_and_links_record()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
        var t0 = BaseTime();
        var message = ValidMessage(drone.SerialNumber, t0, "InFlight");

        await SendAsync(client, message, GatewayKey);

        var flight = Assert.Single(await GetFlightsAsync(drone.Id));
        Assert.Equal(FlightStatus.InProgress, flight.Status);
        Assert.Equal(t0, flight.StartedAt);
        Assert.Null(flight.EndedAt);
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(flight.Id, state.CurrentFlightId);
        Assert.Equal(flight.Id, (await GetRecordAsync(message.MessageId!.Value)).FlightId);
    }

    [Fact]
    public async Task First_idle_message_opens_no_flight()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
        var message = ValidMessage(drone.SerialNumber, BaseTime(), "Idle");

        await SendAsync(client, message, GatewayKey);

        Assert.Empty(await GetFlightsAsync(drone.Id));
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Null(state.CurrentFlightId);
        Assert.Null((await GetRecordAsync(message.MessageId!.Value)).FlightId);
    }

    [Fact]
    public async Task Idle_after_flight_closes_it_and_links_landing_point()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
        var t0 = BaseTime();
        TelemetryMessage[] messages =
        [
            ValidMessage(drone.SerialNumber, t0, "InFlight"),
            ValidMessage(drone.SerialNumber, t0.AddSeconds(2), "InFlight"),
            ValidMessage(drone.SerialNumber, t0.AddSeconds(4), "Idle"),
        ];

        foreach (var message in messages)
        {
            await SendAsync(client, message, GatewayKey);
        }

        var flight = Assert.Single(await GetFlightsAsync(drone.Id));
        Assert.Equal(FlightStatus.Completed, flight.Status);
        Assert.Equal(t0.AddSeconds(4), flight.EndedAt);
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Null(state.CurrentFlightId);
        foreach (var message in messages)
        {
            Assert.Equal(flight.Id, (await GetRecordAsync(message.MessageId!.Value)).FlightId);
        }
    }

    [Fact]
    public async Task Taking_off_after_completed_flight_opens_new_flight()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
        var t0 = BaseTime();
        var takeOff = ValidMessage(drone.SerialNumber, t0.AddSeconds(4), "TakingOff");

        await SendAsync(client, ValidMessage(drone.SerialNumber, t0, "InFlight"), GatewayKey);
        await SendAsync(client, ValidMessage(drone.SerialNumber, t0.AddSeconds(2), "Idle"), GatewayKey);
        await SendAsync(client, takeOff, GatewayKey);

        var flights = await GetFlightsAsync(drone.Id);
        Assert.Equal(2, flights.Count);
        Assert.Equal(FlightStatus.Completed, flights[0].Status);
        Assert.Equal(FlightStatus.InProgress, flights[1].Status);
        Assert.Equal(t0.AddSeconds(4), flights[1].StartedAt);
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(flights[1].Id, state.CurrentFlightId);
        Assert.Equal(flights[1].Id, (await GetRecordAsync(takeOff.MessageId!.Value)).FlightId);
    }

    [Fact]
    public async Task Out_of_order_idle_during_open_flight_does_not_close_it_and_joins_its_track()
    {
        using var client = fixture.Factory.CreateClient();
        var drone = await fixture.CreateDroneAsync();
        var t0 = BaseTime();
        var late = ValidMessage(drone.SerialNumber, t0.AddSeconds(2), "Idle");

        await SendAsync(client, ValidMessage(drone.SerialNumber, t0, "InFlight"), GatewayKey);
        await SendAsync(client, ValidMessage(drone.SerialNumber, t0.AddSeconds(4), "InFlight"), GatewayKey);
        var response = await SendAsync(client, late, GatewayKey);

        Assert.Equal("outOfOrder", await ResultAsync(response));
        var flight = Assert.Single(await GetFlightsAsync(drone.Id));
        Assert.Equal(FlightStatus.InProgress, flight.Status);
        Assert.Null(flight.EndedAt);
        var state = await GetStateAsync(drone.Id);
        Assert.NotNull(state);
        Assert.Equal(flight.Id, state.CurrentFlightId);
        Assert.Equal(flight.Id, (await GetRecordAsync(late.MessageId!.Value)).FlightId);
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

    private static TelemetryMessage ValidMessage(string serialNumber, DateTimeOffset recordedAt, string status) =>
        ValidMessage(serialNumber, recordedAt) with { Status = status };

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

    private async Task<DroneState?> GetStateAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.DroneStates.AsNoTracking().FirstOrDefaultAsync(s => s.DroneId == droneId);
    }

    /// <summary>The drone's flights, oldest first.</summary>
    private async Task<List<Flight>> GetFlightsAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Flights.AsNoTracking()
            .Where(f => f.DroneId == droneId)
            .OrderBy(f => f.StartedAt)
            .ToListAsync();
    }

    private async Task<TelemetryRecord> GetRecordAsync(Guid messageId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TelemetryRecords.AsNoTracking().SingleAsync(t => t.MessageId == messageId);
    }

    private async Task<int> CountRecordsAsync(Guid droneId, Guid? messageId = null)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TelemetryRecords
            .CountAsync(t => t.DroneId == droneId && (messageId == null || t.MessageId == messageId));
    }
}
