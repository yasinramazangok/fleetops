using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Drones;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FleetOps.Api.Features.Telemetry;

/// <summary>
/// Applies the telemetry ingestion rules (data-model.md). Transport-independent: no HTTP types.
/// </summary>
public sealed class TelemetryIngestionService(
    AppDbContext db,
    TimeProvider timeProvider,
    IDroneStateNotifier notifier,
    ILogger<TelemetryIngestionService> logger)
{
    private const string MessageIdUniqueIndex = "ix_telemetry_records_drone_id_message_id";
    private const string DroneStatePrimaryKey = "pk_drone_states";

    /// <summary>Ingests a message that has already passed <see cref="TelemetryMessage.Validate"/>.</summary>
    /// <remarks>
    /// A concurrent write to the same drone's state (version conflict, or two "first" messages both inserting
    /// the state row) is retried once from the start. A second conflict propagates; the sender retries with the
    /// same message id, which is safe because ingestion is idempotent.
    /// </remarks>
    public async Task<TelemetryIngestResult> IngestAsync(TelemetryMessage message, CancellationToken cancellationToken)
    {
        try
        {
            return await IngestOnceAsync(message, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsStateConflict(ex))
        {
            db.ChangeTracker.Clear();
            logger.LogDebug("Telemetry message {MessageId} hit a drone state conflict; retrying once.", message.MessageId);
            return await IngestOnceAsync(message, cancellationToken);
        }
    }

    /// <summary>
    /// One ingestion attempt, data-model.md rules 3–9: unknown drone → rejected, duplicate → no-op, late message →
    /// history only (rule 6); otherwise flight boundary, state update, one commit, then the broadcast.
    /// </summary>
    private async Task<TelemetryIngestResult> IngestOnceAsync(TelemetryMessage message, CancellationToken cancellationToken)
    {
        var messageId = message.MessageId!.Value;
        var serialNumber = message.SerialNumber!.Trim();

        var droneId = await db.Drones
            .Where(d => d.SerialNumber == serialNumber)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (droneId is null)
        {
            logger.LogWarning("Telemetry message {MessageId} rejected: unknown serial number.", messageId);
            return TelemetryIngestResult.UnknownDrone;
        }

        if (await db.TelemetryRecords.AnyAsync(t => t.DroneId == droneId && t.MessageId == messageId, cancellationToken))
        {
            LogDuplicate(droneId.Value, messageId);
            return TelemetryIngestResult.Duplicate;
        }

        var recordedAt = message.RecordedAt!.Value.ToUniversalTime();
        var receivedAt = timeProvider.GetUtcNow();
        var status = Enum.Parse<OperationalStatus>(message.Status!);

        var state = await db.DroneStates.FirstOrDefaultAsync(s => s.DroneId == droneId, cancellationToken);
        var result = TelemetryIngestResult.Accepted;
        Guid? flightId;

        if (state is not null && recordedAt < state.LastTelemetryAt)
        {
            // A late message never opens or closes a flight; it only joins the track of the flight it belongs to.
            result = TelemetryIngestResult.OutOfOrder;
            flightId = await FindFlightAtAsync(droneId.Value, recordedAt, cancellationToken);
        }
        else
        {
            if (state is null)
            {
                // Version starts at 0; ApplyTelemetry increments it to 1.
                state = new DroneState { DroneId = droneId.Value, Version = 0 };
                db.DroneStates.Add(state);
            }

            flightId = await ApplyFlightBoundaryAsync(state, status, recordedAt, cancellationToken);
            ApplyTelemetry(state, message, status, recordedAt, receivedAt);
        }

        db.TelemetryRecords.Add(new TelemetryRecord
        {
            DroneId = droneId.Value,
            FlightId = flightId,
            MessageId = messageId,
            RecordedAt = recordedAt,
            ReceivedAt = receivedAt,
            Latitude = message.Latitude!.Value,
            Longitude = message.Longitude!.Value,
            AltitudeM = message.AltitudeM!.Value,
            SpeedMps = message.SpeedMps!.Value,
            HeadingDeg = message.HeadingDeg!.Value,
            BatteryPct = message.BatteryPct!.Value,
            OperationalStatus = status,
        });

        try
        {
            // One SaveChanges: the history record, the flight change and the state change commit together or not at all.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, MessageIdUniqueIndex))
        {
            // A concurrent request stored the same message between the check and the insert.
            db.ChangeTracker.Clear();
            LogDuplicate(droneId.Value, messageId);
            return TelemetryIngestResult.Duplicate;
        }

        if (result == TelemetryIngestResult.OutOfOrder)
        {
            logger.LogDebug(
                "Telemetry message {MessageId} for drone {DroneId} is out of order; stored in history only.",
                messageId, droneId);
        }
        else
        {
            logger.LogDebug(
                "Telemetry message {MessageId} accepted for drone {DroneId}; state version {Version}, flight {FlightId}.",
                messageId, droneId, state.Version, flightId);

            // Only an accepted in-order message changes the current state; duplicates and late messages push nothing.
            await NotifyAsync(DroneStateResponse.From(state));
        }

        return result;
    }

    /// <summary>The state is already committed: a failed push is logged and never fails ingestion.</summary>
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

    /// <summary>
    /// Opens or closes the current flight from the reported status (state-based, data-model.md rule 7)
    /// and returns the flight the record belongs to.
    /// </summary>
    private async Task<Guid?> ApplyFlightBoundaryAsync(
        DroneState state, OperationalStatus status, DateTimeOffset recordedAt, CancellationToken cancellationToken)
    {
        var currentFlightId = state.CurrentFlightId;

        if (status != OperationalStatus.Idle)
        {
            if (currentFlightId is not null)
            {
                return currentFlightId;
            }

            var flight = new Flight
            {
                Id = Guid.CreateVersion7(),
                DroneId = state.DroneId,
                StartedAt = recordedAt,
                Status = FlightStatus.InProgress,
            };
            db.Flights.Add(flight);
            state.CurrentFlightId = flight.Id;
            return flight.Id;
        }

        if (currentFlightId is null)
        {
            return null;
        }

        // The Idle message that ends the flight is its landing point, so it is linked to the flight.
        var current = await db.Flights.SingleAsync(f => f.Id == currentFlightId, cancellationToken);
        current.EndedAt = recordedAt;
        current.Status = FlightStatus.Completed;
        state.CurrentFlightId = null;
        return current.Id;
    }

    /// <summary>The flight whose [started_at, ended_at] window contains the device time, if any.</summary>
    private Task<Guid?> FindFlightAtAsync(Guid droneId, DateTimeOffset recordedAt, CancellationToken cancellationToken) =>
        db.Flights
            .AsNoTracking()
            .Where(f => f.DroneId == droneId
                && f.StartedAt <= recordedAt
                && (f.EndedAt == null || f.EndedAt >= recordedAt))
            .OrderByDescending(f => f.StartedAt)
            .Select(f => (Guid?)f.Id)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Rule 8: copies the reading into the current state, marks it Online and increments the version (concurrency token).</summary>
    private static void ApplyTelemetry(
        DroneState state, TelemetryMessage message, OperationalStatus status, DateTimeOffset recordedAt, DateTimeOffset receivedAt)
    {
        state.Latitude = message.Latitude!.Value;
        state.Longitude = message.Longitude!.Value;
        state.AltitudeM = message.AltitudeM!.Value;
        state.SpeedMps = message.SpeedMps!.Value;
        state.HeadingDeg = message.HeadingDeg!.Value;
        state.BatteryPct = message.BatteryPct!.Value;
        state.OperationalStatus = status;
        state.LastTelemetryAt = recordedAt;
        state.LastReceivedAt = receivedAt;
        state.ConnectivityStatus = ConnectivityStatus.Online;
        state.Version++;
    }

    /// <summary>A concurrent write to the same state: a version conflict, or a second insert of a drone's first state row.</summary>
    private static bool IsStateConflict(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException || IsUniqueViolation(ex, DroneStatePrimaryKey);

    /// <summary>True if PostgreSQL rejected the save for a unique violation of the named constraint.</summary>
    private static bool IsUniqueViolation(DbUpdateException ex, string constraintName) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == constraintName;

    /// <summary>Logs a duplicate at Debug: resends are expected (the gateway retries) and not a problem.</summary>
    private void LogDuplicate(Guid droneId, Guid messageId) =>
        logger.LogDebug("Telemetry message {MessageId} for drone {DroneId} is a duplicate.", messageId, droneId);
}
