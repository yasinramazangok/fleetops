using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

/// <summary>Mapping of <c>drone_assignments</c>, the operator-to-drone access table (ADR-008).</summary>
public sealed class DroneAssignmentConfiguration : IEntityTypeConfiguration<DroneAssignment>
{
    /// <summary>Composite key (user, drone), so a drone is assigned to a user at most once; cascades with either side.</summary>
    public void Configure(EntityTypeBuilder<DroneAssignment> builder)
    {
        builder.HasKey(a => new { a.UserId, a.DroneId });

        builder.HasOne(a => a.User)
            .WithMany(u => u.Assignments)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Drone)
            .WithMany(d => d.Assignments)
            .HasForeignKey(a => a.DroneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
