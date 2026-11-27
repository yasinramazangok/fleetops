using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FleetOps.Api.Features.Telemetry;

/// <summary>
/// Applies the telemetry ingestion rules (data-model.md). Transport-independent: no HTTP types.
/// </summary>
public sealed class TelemetryIngestionService(
    AppDbContext db,
    TimeProvider timeProvider,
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

        db.TelemetryRecords.Add(new TelemetryRecord
        {
            DroneId = droneId.Value,
            MessageId = messageId,
            RecordedAt = recordedAt,
            ReceivedAt = receivedAt,
            Latitude = message.Latitude!.Value,
            Longitude = message.Longitude!.Value,
            AltitudeM = message.AltitudeM!.Value,
            SpeedMps = message.SpeedMps!.Value,
            HeadingDeg = message.HeadingDeg!.Value,
            BatteryPct = message.BatteryPct!.Value,
            OperationalStatus = Enum.Parse<OperationalStatus>(message.Status!),
        });

        var state = await db.DroneStates.FirstOrDefaultAsync(s => s.DroneId == droneId, cancellationToken);
        var result = TelemetryIngestResult.Accepted;

        if (state is null)
        {
            // Version starts at 0; ApplyTelemetry increments it to 1.
            state = new DroneState { DroneId = droneId.Value, Version = 0 };
            ApplyTelemetry(state, message, recordedAt, receivedAt);
            db.DroneStates.Add(state);
        }
        else if (recordedAt < state.LastTelemetryAt)
        {
            result = TelemetryIngestResult.OutOfOrder;
        }
        else
        {
            ApplyTelemetry(state, message, recordedAt, receivedAt);
        }

        try
        {
            // One SaveChanges: the history record and the state change commit together or not at all.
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
                "Telemetry message {MessageId} accepted for drone {DroneId}; state version {Version}.",
                messageId, droneId, state.Version);
        }

        return result;
    }

    private static void ApplyTelemetry(DroneState state, TelemetryMessage message, DateTimeOffset recordedAt, DateTimeOffset receivedAt)
    {
        state.Latitude = message.Latitude!.Value;
        state.Longitude = message.Longitude!.Value;
        state.AltitudeM = message.AltitudeM!.Value;
        state.SpeedMps = message.SpeedMps!.Value;
        state.HeadingDeg = message.HeadingDeg!.Value;
        state.BatteryPct = message.BatteryPct!.Value;
        state.OperationalStatus = Enum.Parse<OperationalStatus>(message.Status!);
        state.LastTelemetryAt = recordedAt;
        state.LastReceivedAt = receivedAt;
        state.ConnectivityStatus = ConnectivityStatus.Online;
        state.Version++;
    }

    private static bool IsStateConflict(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException || IsUniqueViolation(ex, DroneStatePrimaryKey);

    private static bool IsUniqueViolation(DbUpdateException ex, string constraintName) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == constraintName;

    private void LogDuplicate(Guid droneId, Guid messageId) =>
        logger.LogDebug("Telemetry message {MessageId} for drone {DroneId} is a duplicate.", messageId, droneId);
}
