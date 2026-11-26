namespace FleetOps.Api.Data.Entities;

public class DroneAssignment
{
    public Guid UserId { get; set; }
    public Guid DroneId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }

    public User? User { get; set; }
    public Drone? Drone { get; set; }
}
