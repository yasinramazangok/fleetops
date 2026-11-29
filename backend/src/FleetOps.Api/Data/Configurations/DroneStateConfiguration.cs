using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

/// <summary>Mapping of <c>drone_states</c>, one row per drone holding its last known state.</summary>
public sealed class DroneStateConfiguration : IEntityTypeConfiguration<DroneState>
{
    /// <summary>
    /// Keyed by drone id (one state per drone); <c>version</c> is the EF concurrency token, so two concurrent
    /// updates of the same state cannot both win. Enums are stored as text.
    /// </summary>
    public void Configure(EntityTypeBuilder<DroneState> builder)
    {
        builder.HasKey(s => s.DroneId);

        builder.Property(s => s.Version).IsConcurrencyToken();
        builder.Property(s => s.OperationalStatus).HasConversion<string>();
        builder.Property(s => s.ConnectivityStatus).HasConversion<string>();

        builder.HasOne(s => s.Drone)
            .WithOne(d => d.State)
            .HasForeignKey<DroneState>(s => s.DroneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.CurrentFlight)
            .WithMany()
            .HasForeignKey(s => s.CurrentFlightId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
