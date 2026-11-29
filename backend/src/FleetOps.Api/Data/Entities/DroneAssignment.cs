namespace FleetOps.Api.Data.Entities;

/// <summary>Grants an operator access to one drone; admins see every drone without assignments (ADR-008).</summary>
public class DroneAssignment
{
    public Guid UserId { get; set; }
    public Guid DroneId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }

    public User? User { get; set; }
    public Drone? Drone { get; set; }
}
