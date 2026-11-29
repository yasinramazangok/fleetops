using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Connectivity;
using FleetOps.Api.Features.Drones;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Tests;

/// <summary>
/// SignalR push (ADR-007, api-contract.md §3) against the test server with a real PostgreSQL.
/// Negative cases use a barrier: a later event the connection is expected to receive. A broadcast is awaited
/// before the telemetry response returns, and one connection receives messages in send order, so every event
/// sent before the barrier has arrived once the barrier has.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class FleetHubTests(PostgresApiFixture fixture)
{
    private string GatewayKey =>
        fixture.Factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value.Key;

    [Fact]
    public async Task Connection_without_token_is_rejected()
    {
        await using var connection = fixture.CreateHubConnection(accessToken: null);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    [Fact]
    public async Task Connection_with_invalid_token_is_rejected()
    {
        await using var connection = fixture.CreateHubConnection("not-a-valid-token");

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    [Fact]
    public async Task Operator_receives_assigned_drone_only()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var assigned = await fixture.CreateDroneAsync();
        var unassigned = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, assigned);
        var (connection, events) = await ConnectAsync(operatorUser);
        await using var disposeConnection = connection;

        var message = Message(assigned.SerialNumber, BaseTime());
        await IngestAsync(Message(unassigned.SerialNumber, BaseTime()));
        await IngestAsync(message);

        var received = await events.WaitForAsync(e => DroneId(e) == assigned.Id);
        Assert.Equal(1, received.GetProperty("version").GetInt64());
        Assert.Equal("InFlight", received.GetProperty("operationalStatus").GetString());
        Assert.Equal("Online", received.GetProperty("connectivityStatus").GetString());
        Assert.Equal(message.BatteryPct, received.GetProperty("batteryPct").GetInt32());
        Assert.Equal(message.Latitude, received.GetProperty("latitude").GetDouble());
        Assert.Equal(message.RecordedAt, received.GetProperty("lastTelemetryAt").GetDateTimeOffset());
        Assert.True(received.TryGetProperty("currentFlightId", out _));
        Assert.DoesNotContain(events.Received, e => DroneId(e) == unassigned.Id);
    }

    [Fact]
    public async Task Operator_receives_current_state_of_assigned_drones_on_connect()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var assigned = await fixture.CreateDroneAsync();
        var unassigned = await fixture.CreateDroneAsync();
        var assignedWithoutState = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, assigned, assignedWithoutState);
        var t0 = BaseTime();
        await IngestAsync(Message(assigned.SerialNumber, t0));
        await IngestAsync(Message(assigned.SerialNumber, t0.AddSeconds(2)));
        await IngestAsync(Message(unassigned.SerialNumber, t0));

        var (connection, events) = await ConnectAsync(operatorUser);
        await using var disposeConnection = connection;

        // Received without any telemetry after connecting.
        var received = await events.WaitForAsync(e => DroneId(e) == assigned.Id);
        Assert.Equal(2, Version(received));
        Assert.Equal("Online", received.GetProperty("connectivityStatus").GetString());

        // Barrier: a later group event arrives after every message sent on connect.
        await IngestAsync(Message(assigned.SerialNumber, t0.AddSeconds(4)));
        await events.WaitForAsync(e => DroneId(e) == assigned.Id && Version(e) == 3);
        Assert.Equal([2L, 3L], events.Received.Where(e => DroneId(e) == assigned.Id).Select(Version));
        Assert.DoesNotContain(events.Received, e => DroneId(e) == unassigned.Id || DroneId(e) == assignedWithoutState.Id);
    }

    [Fact]
    public async Task Admin_receives_every_drone_once()
    {
        var first = await fixture.CreateDroneAsync();
        var second = await fixture.CreateDroneAsync();
        var (connection, events) = await ConnectAsync(fixture.Admin);
        await using var disposeConnection = connection;

        var t0 = BaseTime();
        await IngestAsync(Message(first.SerialNumber, t0));
        await IngestAsync(Message(second.SerialNumber, t0));
        await IngestAsync(Message(first.SerialNumber, t0.AddSeconds(2)));

        // The second message for the first drone is the barrier: any duplicate of an earlier event precedes it.
        await events.WaitForAsync(e => DroneId(e) == first.Id && Version(e) == 2);
        Assert.Equal([1L, 2L], events.Received.Where(e => DroneId(e) == first.Id).Select(Version));
        Assert.Single(events.Received, e => DroneId(e) == second.Id);
    }

    [Fact]
    public async Task Duplicate_and_out_of_order_messages_push_nothing()
    {
        var drone = await fixture.CreateDroneAsync();
        var (connection, events) = await ConnectAsync(fixture.Admin);
        await using var disposeConnection = connection;
        var t0 = BaseTime();
        var accepted = Message(drone.SerialNumber, t0.AddSeconds(2));

        Assert.Equal("accepted", await IngestAsync(accepted));
        Assert.Equal("duplicate", await IngestAsync(accepted));
        Assert.Equal("outOfOrder", await IngestAsync(Message(drone.SerialNumber, t0)));
        Assert.Equal("accepted", await IngestAsync(Message(drone.SerialNumber, t0.AddSeconds(4))));

        await events.WaitForAsync(e => DroneId(e) == drone.Id && Version(e) == 2);
        Assert.Equal([1L, 2L], events.Received.Where(e => DroneId(e) == drone.Id).Select(Version));
    }

    [Fact]
    public async Task Staleness_transition_is_pushed_to_assigned_operator()
    {
        var operatorUser = await fixture.CreateUserAsync(UserRole.Operator);
        var drone = await fixture.CreateDroneAsync();
        await fixture.AssignAsync(operatorUser, drone);
        var (connection, events) = await ConnectAsync(operatorUser);
        await using var disposeConnection = connection;
        await IngestAsync(Message(drone.SerialNumber, BaseTime()));
        await events.WaitForAsync(e => DroneId(e) == drone.Id && Version(e) == 1);

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var transitions = await CreateConnectivityService(
                scope, DateTimeOffset.UtcNow.AddSeconds(11),
                scope.ServiceProvider.GetRequiredService<IDroneStateNotifier>()).RunOnceAsync(CancellationToken.None);
            Assert.Contains(transitions, t => t.DroneId == drone.Id && t.Version == 2);
        }

        var received = await events.WaitForAsync(e => DroneId(e) == drone.Id && Version(e) == 2);
        Assert.Equal("Stale", received.GetProperty("connectivityStatus").GetString());
    }

    [Fact]
    public async Task Failed_push_does_not_fail_ingestion()
    {
        var drone = await fixture.CreateDroneAsync();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var ingestion = new TelemetryIngestionService(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            TimeProvider.System,
            new ThrowingNotifier(),
            NullLogger<TelemetryIngestionService>.Instance);

        var result = await ingestion.IngestAsync(Message(drone.SerialNumber, BaseTime()), CancellationToken.None);

        Assert.Equal(TelemetryIngestResult.Accepted, result);
        Assert.Equal(1, (await GetStateAsync(drone.Id))?.Version);
    }

    [Fact]
    public async Task Failed_push_does_not_fail_staleness_round()
    {
        var drone = await fixture.CreateDroneAsync();
        await IngestAsync(Message(drone.SerialNumber, BaseTime()));

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var transitions = await CreateConnectivityService(scope, DateTimeOffset.UtcNow.AddSeconds(11), new ThrowingNotifier())
            .RunOnceAsync(CancellationToken.None);

        Assert.Contains(transitions, t => t.DroneId == drone.Id && t.To == ConnectivityStatus.Stale);
        Assert.Equal(ConnectivityStatus.Stale, (await GetStateAsync(drone.Id))?.ConnectivityStatus);
    }

    /// <summary>
    /// Connects and waits until the server's <c>OnConnectedAsync</c> has finished (groups joined, current states
    /// sent). <c>StartAsync</c> completes at the handshake, before that. The server reads client messages only
    /// after <c>OnConnectedAsync</c>, so the error reply to an invocation arrives after every message it sent.
    /// The hub has no client-callable methods, so the invocation must fail.
    /// </summary>
    private async Task<(HubConnection Connection, EventRecorder Events)> ConnectAsync(TestUser user)
    {
        var connection = fixture.CreateHubConnection(await fixture.LoginAsync(user));
        var events = new EventRecorder(connection);
        await connection.StartAsync();

        await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync("JoinGroup", "admins"));
        return (connection, events);
    }

    private async Task<string?> IngestAsync(TelemetryMessage message)
    {
        using var client = fixture.Factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/telemetry") { Content = JsonContent.Create(message) };
        request.Headers.Add(TelemetryEndpoints.GatewayKeyHeader, GatewayKey);
        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("result").GetString();
    }

    private static ConnectivityService CreateConnectivityService(
        AsyncServiceScope scope, DateTimeOffset now, IDroneStateNotifier notifier) => new(
        scope.ServiceProvider.GetRequiredService<AppDbContext>(),
        new FixedTimeProvider(now),
        Options.Create(new ConnectivityOptions()),
        notifier,
        NullLogger<ConnectivityService>.Instance);

    private async Task<DroneState?> GetStateAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.DroneStates.AsNoTracking().FirstOrDefaultAsync(s => s.DroneId == droneId);
    }

    private static Guid DroneId(JsonElement state) => state.GetProperty("droneId").GetGuid();

    private static long Version(JsonElement state) => state.GetProperty("version").GetInt64();

    /// <summary>Whole seconds in the past, so values survive the timestamptz round trip exactly.</summary>
    private static DateTimeOffset BaseTime()
    {
        var now = DateTimeOffset.UtcNow.AddSeconds(-10);
        return new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
    }

    private static TelemetryMessage Message(string serialNumber, DateTimeOffset recordedAt) => new(
        MessageId: Guid.NewGuid(),
        SerialNumber: serialNumber,
        RecordedAt: recordedAt,
        Latitude: 36.9005,
        Longitude: 34.9008,
        AltitudeM: 42.5,
        SpeedMps: 8.3,
        HeadingDeg: 270,
        BatteryPct: 81,
        Status: "InFlight");

    /// <summary>Records <c>DroneStateChanged</c> payloads as raw JSON, so the wire shape is asserted too.</summary>
    private sealed class EventRecorder
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
        private readonly Channel<JsonElement> _channel = Channel.CreateUnbounded<JsonElement>();

        public EventRecorder(HubConnection connection) =>
            connection.On<JsonElement>("DroneStateChanged", state => _channel.Writer.TryWrite(state));

        /// <summary>Events read so far, in arrival order.</summary>
        public List<JsonElement> Received { get; } = [];

        public async Task<JsonElement> WaitForAsync(Func<JsonElement, bool> match)
        {
            using var timeout = new CancellationTokenSource(Timeout);
            while (true)
            {
                var state = await _channel.Reader.ReadAsync(timeout.Token);
                Received.Add(state);
                if (match(state))
                {
                    return state;
                }
            }
        }
    }

    private sealed class ThrowingNotifier : IDroneStateNotifier
    {
        public Task DroneStateChangedAsync(DroneStateResponse state) =>
            throw new InvalidOperationException("Push failed.");
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
