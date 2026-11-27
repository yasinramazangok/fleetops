using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetOps.Api.Data;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Tests;

/// <summary>
/// The database is shared by the whole collection, so each test creates its own users and drones
/// and asserts only on those.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class DroneEndpointsTests(PostgresApiFixture fixture)
{
    private static readonly string[] DroneFields =
        ["id", "name", "serialNumber", "model", "homeLatitude", "homeLongitude", "state"];

    private static readonly string[] StateFields =
    [
        "droneId", "version", "operationalStatus", "connectivityStatus", "latitude", "longitude",
        "altitudeM", "speedMps", "headingDeg", "batteryPct", "lastTelemetryAt", "lastReceivedAt", "currentFlightId",
    ];

    [Theory]
    [InlineData("/api/drones")]
    [InlineData("/api/drones/0194c3a0-0000-7000-8000-000000000001")]
    public async Task Request_without_token_returns_401(string url)
    {
        using var client = fixture.Factory.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_sees_all_drones()
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        var someOperator = await fixture.CreateUserAsync(UserRole.Operator);
        var assigned = await fixture.CreateDroneAsync();
        var unassigned = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(someOperator, assigned);
        using var client = await fixture.CreateAuthenticatedClientAsync(admin);

        var ids = (await ListAsync(client)).Select(Id).ToList();

        Assert.Contains(assigned.Id, ids);
        Assert.Contains(unassigned.Id, ids);
    }

    [Fact]
    public async Task Operator_sees_only_assigned_drones_ordered_by_name()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var otherOperator = await fixture.CreateUserAsync(UserRole.Operator);
        var charlie = await fixture.CreateDroneAsync($"Charlie-{suffix}");
        var alpha = await fixture.CreateDroneAsync($"Alpha-{suffix}");
        var bravo = await fixture.CreateDroneAsync($"Bravo-{suffix}");
        var otherOperatorsDrone = await fixture.CreateDroneAsync();
        await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, charlie, alpha, bravo);
        await fixture.AssignAsync(otherOperator, otherOperatorsDrone);
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);

        var ids = (await ListAsync(client)).Select(Id).ToList();

        Assert.Equal([alpha.Id, bravo.Id, charlie.Id], ids);
    }

    [Fact]
    public async Task Operator_gets_404_for_unassigned_drone_that_admin_can_get()
    {
        var admin = await fixture.CreateUserAsync(UserRole.Admin);
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        using var adminClient = await fixture.CreateAuthenticatedClientAsync(admin);
        using var operatorClient = await fixture.CreateAuthenticatedClientAsync(operatorUser);

        var operatorResponse = await operatorClient.GetAsync($"/api/drones/{drone.Id}");
        var adminResponse = await adminClient.GetAsync($"/api/drones/{drone.Id}");

        Assert.Equal(HttpStatusCode.NotFound, operatorResponse.StatusCode);
        Assert.Equal("application/problem+json", operatorResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.Equal(drone.Id, Id(await adminResponse.Content.ReadFromJsonAsync<JsonElement>()));
    }

    [Fact]
    public async Task Unknown_drone_returns_same_404_as_not_permitted_drone()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var notPermitted = await fixture.CreateDroneAsync();
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);

        var notPermittedResponse = await client.GetAsync($"/api/drones/{notPermitted.Id}");
        var unknownResponse = await client.GetAsync($"/api/drones/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Equal(notPermittedResponse.StatusCode, unknownResponse.StatusCode);
        Assert.Equal(
            notPermittedResponse.Content.Headers.ContentType?.MediaType,
            unknownResponse.Content.Headers.ContentType?.MediaType);

        var notPermittedBody = await notPermittedResponse.Content.ReadFromJsonAsync<JsonElement>();
        var unknownBody = await unknownResponse.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var property in new[] { "status", "title", "type", "detail" })
        {
            Assert.Equal(PropertyText(notPermittedBody, property), PropertyText(unknownBody, property));
        }
    }

    [Fact]
    public async Task State_is_null_before_telemetry_and_version_1_after_first_message()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, drone);
        using var client = await fixture.CreateAuthenticatedClientAsync(operatorUser);

        var listItem = Assert.Single(await ListAsync(client));
        var detailBefore = await client.GetFromJsonAsync<JsonElement>($"/api/drones/{drone.Id}");

        AssertFields(DroneFields, listItem);
        AssertFields(DroneFields, detailBefore);
        Assert.Equal(JsonValueKind.Null, listItem.GetProperty("state").ValueKind);
        Assert.Equal(JsonValueKind.Null, detailBefore.GetProperty("state").ValueKind);
        Assert.Equal(drone.SerialNumber, detailBefore.GetProperty("serialNumber").GetString());
        Assert.Equal(drone.Name, detailBefore.GetProperty("name").GetString());

        await SendTelemetryAsync(drone.SerialNumber);
        var detailAfter = await client.GetFromJsonAsync<JsonElement>($"/api/drones/{drone.Id}");

        var state = detailAfter.GetProperty("state");
        AssertFields(StateFields, state);
        Assert.Equal(drone.Id, state.GetProperty("droneId").GetGuid());
        Assert.Equal(1, state.GetProperty("version").GetInt64());
        Assert.Equal("Idle", state.GetProperty("operationalStatus").GetString());
        Assert.Equal("Online", state.GetProperty("connectivityStatus").GetString());
        Assert.Equal(77, state.GetProperty("batteryPct").GetInt32());
        Assert.Equal(TimeSpan.Zero, state.GetProperty("lastReceivedAt").GetDateTimeOffset().Offset);
        Assert.Equal(JsonValueKind.Null, state.GetProperty("currentFlightId").ValueKind);
    }

    private async Task SendTelemetryAsync(string serialNumber)
    {
        var gatewayKey = fixture.Factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value.Key;
        using var gateway = fixture.Factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/telemetry")
        {
            Content = JsonContent.Create(new TelemetryMessage(
                MessageId: Guid.NewGuid(),
                SerialNumber: serialNumber,
                RecordedAt: DateTimeOffset.UtcNow.AddSeconds(-1),
                Latitude: 36.9005,
                Longitude: 34.9008,
                AltitudeM: 0,
                SpeedMps: 0,
                HeadingDeg: 0,
                BatteryPct: 77,
                Status: "Idle")),
        };
        request.Headers.Add(TelemetryEndpoints.GatewayKeyHeader, gatewayKey);

        var response = await gateway.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/drones");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        return [.. body.EnumerateArray()];
    }

    private static Guid Id(JsonElement drone) => drone.GetProperty("id").GetGuid();

    private static void AssertFields(string[] expected, JsonElement element) =>
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));

    private static string? PropertyText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : null;
}
