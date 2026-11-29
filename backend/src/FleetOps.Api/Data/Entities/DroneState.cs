namespace FleetOps.Api.Data.Entities;

/// <summary>
/// The last known state of a drone (<c>drone_states</c>), updated only by in-order telemetry (data-model.md rules 6, 8)
/// and by the connectivity check.
/// </summary>
public class DroneState
{
    public Guid DroneId { get; set; }

    /// <summary>Incremented by the application on every state change; EF concurrency token.</summary>
    public long Version { get; set; }

    public OperationalStatus OperationalStatus { get; set; }
    public ConnectivityStatus ConnectivityStatus { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AltitudeM { get; set; }
    public double SpeedMps { get; set; }
    public double HeadingDeg { get; set; }
    public int BatteryPct { get; set; }

    /// <summary>Device timestamp of the latest applied telemetry; used for ordering.</summary>
    public DateTimeOffset LastTelemetryAt { get; set; }

    /// <summary>Server receive time of the latest applied telemetry; used for staleness.</summary>
    public DateTimeOffset LastReceivedAt { get; set; }

    /// <summary>The open flight, if the drone is airborne; null while Idle.</summary>
    public Guid? CurrentFlightId { get; set; }

    public Drone? Drone { get; set; }
    public Flight? CurrentFlight { get; set; }
}
