namespace FleetOps.Api.Data.Entities;

public class Flight
{
    public Guid Id { get; set; }
    public Guid DroneId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public FlightStatus Status { get; set; }

    public Drone? Drone { get; set; }
}
