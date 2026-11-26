using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Drone> Drones => Set<Drone>();
    public DbSet<DroneAssignment> DroneAssignments => Set<DroneAssignment>();
    public DbSet<DroneState> DroneStates => Set<DroneState>();
    public DbSet<Flight> Flights => Set<Flight>();
    public DbSet<TelemetryRecord> TelemetryRecords => Set<TelemetryRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
