namespace FleetOps.Api.Data.Entities;

public class Drone
{
    public Guid Id { get; set; }
    public required string SerialNumber { get; set; }
    public required string Name { get; set; }
    public required string Model { get; set; }
    public double HomeLatitude { get; set; }
    public double HomeLongitude { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public DroneState? State { get; set; }
    public List<DroneAssignment> Assignments { get; set; } = [];
    public List<Flight> Flights { get; set; } = [];
}
