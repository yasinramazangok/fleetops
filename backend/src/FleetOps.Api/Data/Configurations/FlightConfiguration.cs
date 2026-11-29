using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

/// <summary>Mapping of <c>flights</c>, derived by the server from telemetry (data-model.md rule 7).</summary>
public sealed class FlightConfiguration : IEntityTypeConfiguration<Flight>
{
    /// <summary>Status stored as text; a drone with flights cannot be deleted (history is kept).</summary>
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
