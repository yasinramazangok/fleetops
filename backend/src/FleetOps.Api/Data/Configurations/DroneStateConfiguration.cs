using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

public sealed class DroneStateConfiguration : IEntityTypeConfiguration<DroneState>
{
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
