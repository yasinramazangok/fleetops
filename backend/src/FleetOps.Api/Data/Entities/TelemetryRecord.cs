namespace FleetOps.Api.Data.Entities;

/// <summary>One stored telemetry message (append-only history), including late ones (data-model.md rule 5).</summary>
public class TelemetryRecord
{
    public long Id { get; set; }
    public Guid DroneId { get; set; }

    /// <summary>The flight the message belongs to; null for an in-order Idle message outside a flight, or a late message that falls in no flight's time window (rule 7).</summary>
    public Guid? FlightId { get; set; }

    /// <summary>Sender-assigned id, unique per drone; a resend with the same id is a duplicate (rule 4).</summary>
    public Guid MessageId { get; set; }

    /// <summary>Device time.</summary>
    public DateTimeOffset RecordedAt { get; set; }

    /// <summary>Server time.</summary>
    public DateTimeOffset ReceivedAt { get; set; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AltitudeM { get; set; }
    public double SpeedMps { get; set; }
    public double HeadingDeg { get; set; }
    public int BatteryPct { get; set; }
    public OperationalStatus OperationalStatus { get; set; }

    public Drone? Drone { get; set; }
    public Flight? Flight { get; set; }
}
