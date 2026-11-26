namespace FleetOps.Api.Data.Entities;

public class TelemetryRecord
{
    public long Id { get; set; }
    public Guid DroneId { get; set; }
    public Guid? FlightId { get; set; }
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
