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

    /// <summary>Ingests a message that has already passed <see cref="TelemetryMessage.Validate"/>.</summary>
    public async Task<TelemetryIngestResult> IngestAsync(TelemetryMessage message, CancellationToken cancellationToken)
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

        db.TelemetryRecords.Add(new TelemetryRecord
        {
            DroneId = droneId.Value,
            MessageId = messageId,
            RecordedAt = message.RecordedAt!.Value.ToUniversalTime(),
            ReceivedAt = timeProvider.GetUtcNow(),
            Latitude = message.Latitude!.Value,
            Longitude = message.Longitude!.Value,
            AltitudeM = message.AltitudeM!.Value,
            SpeedMps = message.SpeedMps!.Value,
            HeadingDeg = message.HeadingDeg!.Value,
            BatteryPct = message.BatteryPct!.Value,
            OperationalStatus = Enum.Parse<OperationalStatus>(message.Status!),
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: MessageIdUniqueIndex,
        })
        {
            // A concurrent request stored the same message between the check and the insert.
            db.ChangeTracker.Clear();
            LogDuplicate(droneId.Value, messageId);
            return TelemetryIngestResult.Duplicate;
        }

        logger.LogDebug("Telemetry message {MessageId} accepted for drone {DroneId}.", messageId, droneId);
        return TelemetryIngestResult.Accepted;
    }

    private void LogDuplicate(Guid droneId, Guid messageId) =>
        logger.LogDebug("Telemetry message {MessageId} for drone {DroneId} is a duplicate.", messageId, droneId);
}
