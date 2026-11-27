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

    private static TelemetryMessage ValidMessage(string serialNumber) => new(
        MessageId: Guid.NewGuid(),
        SerialNumber: serialNumber,
        RecordedAt: DateTimeOffset.UtcNow,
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

    private async Task<int> CountRecordsAsync(Guid droneId, Guid? messageId = null)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TelemetryRecords
            .CountAsync(t => t.DroneId == droneId && (messageId == null || t.MessageId == messageId));
    }
}
