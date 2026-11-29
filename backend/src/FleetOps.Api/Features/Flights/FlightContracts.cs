using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;

namespace FleetOps.Api.Features.Flights;

/// <summary>Bounds for the <c>limit</c> query parameter of the drone flight list.</summary>
public static class FlightLimits
{
    public const int Default = 20;
    public const int Min = 1;
    public const int Max = 100;
}

/// <summary>The "FlightSummary" shape.</summary>
public sealed record FlightSummaryResponse(
    Guid Id,
    Guid DroneId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    FlightStatus Status)
{
    /// <summary>Maps a flight entity; <c>EndedAt</c> is null while the flight is in progress.</summary>
    public static FlightSummaryResponse From(Flight flight) => new(
        flight.Id,
        flight.DroneId,
        flight.StartedAt,
        flight.EndedAt,
        flight.Status);
}

/// <summary>The "TrackPoint" shape: one telemetry record of a flight.</summary>
public sealed record TrackPointResponse(
    DateTimeOffset RecordedAt,
    double Latitude,
    double Longitude,
    double AltitudeM,
    double SpeedMps,
    int BatteryPct,
    OperationalStatus Status);
