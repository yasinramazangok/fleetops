using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

public sealed class FlightConfiguration : IEntityTypeConfiguration<Flight>
{
    public void Configure(EntityTypeBuilder<Flight> builder)
    {
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Status).HasConversion<string>();

        builder.HasOne(f => f.Drone)
            .WithMany(d => d.Flights)
            .HasForeignKey(f => f.DroneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
