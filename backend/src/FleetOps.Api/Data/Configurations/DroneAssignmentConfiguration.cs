using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

public sealed class DroneAssignmentConfiguration : IEntityTypeConfiguration<DroneAssignment>
{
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
