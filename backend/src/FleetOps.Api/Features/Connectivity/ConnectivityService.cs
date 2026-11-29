using FleetOps.Api.Data;
using FleetOps.Api.Features.Drones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Features.Connectivity;

/// <summary>One committed connectivity change of a drone, with the state version it produced.</summary>
public sealed record ConnectivityTransition(Guid DroneId, ConnectivityStatus From, ConnectivityStatus To, long Version);

/// <summary>
/// Applies the staleness rule (data-model.md "Connectivity (staleness)"). Only moves a drone down
/// (Online → Stale, Online/Stale → Offline); recovery to Online happens through telemetry ingestion.
/// </summary>
public sealed class ConnectivityService(
    AppDbContext db,
    TimeProvider timeProvider,
    IOptions<ConnectivityOptions> options,
    IDroneStateNotifier notifier,
    ILogger<ConnectivityService> logger)
{
    private readonly ConnectivityOptions _options = options.Value;

    /// <summary>The connectivity status for the time elapsed since the last received message.</summary>
    public static ConnectivityStatus StatusFor(TimeSpan elapsed, ConnectivityOptions options) =>
        elapsed > TimeSpan.FromSeconds(options.OfflineAfterSeconds) ? ConnectivityStatus.Offline
        : elapsed > TimeSpan.FromSeconds(options.StaleAfterSeconds) ? ConnectivityStatus.Stale
        : ConnectivityStatus.Online;

    /// <summary>Evaluates every drone state once and persists the transitions that are due.</summary>
    /// <remarks>
    /// Each drone is saved on its own, guarded by the <c>version</c> concurrency token. If ingestion updated the
    /// row in the meantime, the update conflicts and the drone is skipped for this round: the fresher telemetry
    /// wins and the next round evaluates it again. Nothing is retried here, so telemetry is never overwritten.
    /// </remarks>
    public async Task<IReadOnlyList<ConnectivityTransition>> RunOnceAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var staleCutoff = now - TimeSpan.FromSeconds(_options.StaleAfterSeconds);
        var offlineCutoff = now - TimeSpan.FromSeconds(_options.OfflineAfterSeconds);

        // Only rows that must move down: Online past the stale threshold, or not yet Offline past the offline one.
        var candidates = await db.DroneStates
            .Where(s => s.LastReceivedAt < staleCutoff
                && s.ConnectivityStatus != ConnectivityStatus.Offline
                && (s.ConnectivityStatus == ConnectivityStatus.Online || s.LastReceivedAt < offlineCutoff))
            .ToListAsync(cancellationToken);

        var transitions = new List<ConnectivityTransition>();
        var committedStates = new List<DroneStateResponse>();

        foreach (var state in candidates)
        {
            var from = state.ConnectivityStatus;
            var to = StatusFor(now - state.LastReceivedAt, _options);
            if (to == from)
            {
                db.Entry(state).State = EntityState.Detached;
                continue;
            }

            state.ConnectivityStatus = to;
            state.Version++;

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.Entry(state).State = EntityState.Detached;
                logger.LogDebug(
                    "Connectivity change for drone {DroneId} skipped: state changed concurrently.", state.DroneId);
                continue;
            }

            logger.LogInformation(
                "Drone {DroneId} connectivity {From} -> {To} (version {Version}).", state.DroneId, from, to, state.Version);
            transitions.Add(new ConnectivityTransition(state.DroneId, from, to, state.Version));
            committedStates.Add(DroneStateResponse.From(state));
        }

        // Only committed transitions are pushed, to the clients permitted to see the drone.
        foreach (var committed in committedStates)
        {
            await NotifyAsync(committed);
        }

        return transitions;
    }

    /// <summary>The transition is already committed: a failed push is logged and never fails the round.</summary>
    private async Task NotifyAsync(DroneStateResponse state)
    {
        try
        {
            await notifier.DroneStateChangedAsync(state);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex, "Failed to push state version {Version} of drone {DroneId}.", state.Version, state.DroneId);
        }
    }
}
