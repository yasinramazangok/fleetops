namespace FleetOps.Api.Data.Entities;

/// <summary>One flight, from the first in-order non-Idle message to the next in-order Idle message (data-model.md rule 7).</summary>
public class Flight
{
    public Guid Id { get; set; }
    public Guid DroneId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    /// <summary>Device time of the Idle message that ended the flight; null while in progress.</summary>
    public DateTimeOffset? EndedAt { get; set; }
    public FlightStatus Status { get; set; }

    public Drone? Drone { get; set; }
}
