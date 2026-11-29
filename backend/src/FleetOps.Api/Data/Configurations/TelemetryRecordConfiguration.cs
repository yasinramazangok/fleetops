using FleetOps.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetOps.Api.Data.Configurations;

/// <summary>Mapping of <c>telemetry_records</c>, the append-only raw history.</summary>
public sealed class TelemetryRecordConfiguration : IEntityTypeConfiguration<TelemetryRecord>
{
    /// <summary>
    /// Unique (drone, message id) makes ingestion idempotent (data-model.md rule 4); (drone, recorded_at) serves
    /// track queries. Referenced drones and flights cannot be deleted.
    /// </summary>
    public void Configure(EntityTypeBuilder<TelemetryRecord> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).UseIdentityByDefaultColumn();
        builder.Property(t => t.OperationalStatus).HasConversion<string>();

        builder.HasIndex(t => new { t.DroneId, t.MessageId }).IsUnique();
        builder.HasIndex(t => new { t.DroneId, t.RecordedAt });

        builder.HasOne(t => t.Drone)
            .WithMany()
            .HasForeignKey(t => t.DroneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Flight)
            .WithMany()
            .HasForeignKey(t => t.FlightId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
