using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Connectivity;
using FleetOps.Api.Features.Drones;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Tests;

/// <summary>
/// The staleness rule: Online → Stale → Offline by threshold, back to Online through new telemetry, drones without
/// state ignored, and a repeated round changing nothing.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class ConnectivityServiceTests(PostgresApiFixture fixture)
{
    private const long InitialVersion = 3;

    [Fact]
    public async Task Five_seconds_after_last_message_stays_online()
    {
        var (droneId, t0) = await CreateDroneWithStateAsync(ConnectivityStatus.Online);

        var transitions = await RunOnceAtAsync(t0.AddSeconds(5));

        Assert.DoesNotContain(transitions, t => t.DroneId == droneId);
        var state = await GetStateAsync(droneId);
        Assert.Equal(ConnectivityStatus.Online, state!.ConnectivityStatus);
        Assert.Equal(InitialVersion, state.Version);
    }

    [Fact]
    public async Task Eleven_seconds_after_last_message_becomes_stale()
    {
        var (droneId, t0) = await CreateDroneWithStateAsync(ConnectivityStatus.Online);

        var transitions = await RunOnceAtAsync(t0.AddSeconds(11));

        var transition = Assert.Single(transitions, t => t.DroneId == droneId);
        Assert.Equal(new ConnectivityTransition(droneId, ConnectivityStatus.Online, ConnectivityStatus.Stale, InitialVersion + 1), transition);
        var state = await GetStateAsync(droneId);
        Assert.Equal(ConnectivityStatus.Stale, state!.ConnectivityStatus);
        Assert.Equal(InitialVersion + 1, state.Version);
    }

    [Theory]
    [InlineData(ConnectivityStatus.Online)]
    [InlineData(ConnectivityStatus.Stale)]
    public async Task Sixty_one_seconds_after_last_message_becomes_offline(ConnectivityStatus initial)
    {
        var (droneId, t0) = await CreateDroneWithStateAsync(initial);

        var transitions = await RunOnceAtAsync(t0.AddSeconds(61));

        var transition = Assert.Single(transitions, t => t.DroneId == droneId);
        Assert.Equal(initial, transition.From);
        Assert.Equal(ConnectivityStatus.Offline, transition.To);
        var state = await GetStateAsync(droneId);
        Assert.Equal(ConnectivityStatus.Offline, state!.ConnectivityStatus);
        Assert.Equal(InitialVersion + 1, state.Version);
    }

    [Fact]
    public async Task Offline_drone_is_online_again_after_new_telemetry()
    {
        var (droneId, t0) = await CreateDroneWithStateAsync(ConnectivityStatus.Online);
        await RunOnceAtAsync(t0.AddSeconds(61));
        var serialNumber = await GetSerialNumberAsync(droneId);

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var ingestion = scope.ServiceProvider.GetRequiredService<TelemetryIngestionService>();
            var result = await ingestion.IngestAsync(Message(serialNumber, t0.AddSeconds(61)), CancellationToken.None);
            Assert.Equal(TelemetryIngestResult.Accepted, result);
        }

        var state = await GetStateAsync(droneId);
        Assert.Equal(ConnectivityStatus.Online, state!.ConnectivityStatus);
        Assert.Equal(InitialVersion + 2, state.Version);
    }

    [Fact]
    public async Task Drone_without_state_is_ignored()
    {
        var drone = await fixture.CreateDroneAsync();

        var transitions = await RunOnceAtAsync(DateTimeOffset.UtcNow.AddHours(1));

        Assert.DoesNotContain(transitions, t => t.DroneId == drone.Id);
        Assert.Null(await GetStateAsync(drone.Id));
    }

    [Fact]
    public async Task Second_run_at_same_time_changes_nothing()
    {
        var (droneId, t0) = await CreateDroneWithStateAsync(ConnectivityStatus.Online);
        var now = t0.AddSeconds(11);

        await RunOnceAtAsync(now);
        var second = await RunOnceAtAsync(now);

        Assert.DoesNotContain(second, t => t.DroneId == droneId);
        var state = await GetStateAsync(droneId);
        Assert.Equal(ConnectivityStatus.Stale, state!.ConnectivityStatus);
        Assert.Equal(InitialVersion + 1, state.Version);
    }

    [Theory]
    [InlineData(10, ConnectivityStatus.Online)]
    [InlineData(10.001, ConnectivityStatus.Stale)]
    [InlineData(60, ConnectivityStatus.Stale)]
    [InlineData(60.001, ConnectivityStatus.Offline)]
    public void Status_for_elapsed_time_follows_thresholds(double seconds, ConnectivityStatus expected) =>
        Assert.Equal(expected, ConnectivityService.StatusFor(TimeSpan.FromSeconds(seconds), new ConnectivityOptions()));

    private async Task<IReadOnlyList<ConnectivityTransition>> RunOnceAtAsync(DateTimeOffset now)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var service = new ConnectivityService(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            new FixedTimeProvider(now),
            Options.Create(new ConnectivityOptions()),
            scope.ServiceProvider.GetRequiredService<IDroneStateNotifier>(),
            NullLogger<ConnectivityService>.Instance);
        return await service.RunOnceAsync(CancellationToken.None);
    }

    /// <summary>A drone whose last message was received at a whole second in the past (timestamptz round trip).</summary>
    private async Task<(Guid DroneId, DateTimeOffset LastReceivedAt)> CreateDroneWithStateAsync(ConnectivityStatus status)
    {
        var drone = await fixture.CreateDroneAsync();
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        var t0 = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DroneStates.Add(new DroneState
        {
            DroneId = drone.Id,
            Version = InitialVersion,
            OperationalStatus = OperationalStatus.InFlight,
            ConnectivityStatus = status,
            Latitude = 36.9,
            Longitude = 34.9,
            AltitudeM = 40,
            SpeedMps = 8,
            HeadingDeg = 90,
            BatteryPct = 70,
            LastTelemetryAt = t0,
            LastReceivedAt = t0,
        });
        await db.SaveChangesAsync();
        return (drone.Id, t0);
    }

    private static TelemetryMessage Message(string serialNumber, DateTimeOffset recordedAt) => new(
        MessageId: Guid.NewGuid(),
        SerialNumber: serialNumber,
        RecordedAt: recordedAt,
        Latitude: 36.9,
        Longitude: 34.9,
        AltitudeM: 40,
        SpeedMps: 8,
        HeadingDeg: 90,
        BatteryPct: 69,
        Status: "InFlight");

    private async Task<string> GetSerialNumberAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Drones.Where(d => d.Id == droneId).Select(d => d.SerialNumber).SingleAsync();
    }

    private async Task<DroneState?> GetStateAsync(Guid droneId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.DroneStates.AsNoTracking().FirstOrDefaultAsync(s => s.DroneId == droneId);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
