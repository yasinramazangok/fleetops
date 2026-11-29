using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

/// <summary>Mapping of <c>drones</c>, the registered drone identities.</summary>
public sealed class DroneConfiguration : IEntityTypeConfiguration<Drone>
{
    /// <summary>Unique serial number: ingestion resolves the drone by it (data-model.md rule 3).</summary>
    public void Configure(EntityTypeBuilder<Drone> builder)
    {
        builder.HasKey(d => d.Id);
        builder.HasIndex(d => d.SerialNumber).IsUnique();
    }
}
