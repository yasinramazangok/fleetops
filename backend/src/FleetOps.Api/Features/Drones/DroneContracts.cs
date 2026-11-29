using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;

namespace FleetOps.Api.Features.Drones;

/// <summary>Current state of a drone; the "DroneState" shape used in REST and SignalR.</summary>
public sealed record DroneStateResponse(
    Guid DroneId,
    long Version,
    OperationalStatus OperationalStatus,
    ConnectivityStatus ConnectivityStatus,
    double Latitude,
    double Longitude,
    double AltitudeM,
    double SpeedMps,
    double HeadingDeg,
    int BatteryPct,
    DateTimeOffset LastTelemetryAt,
    DateTimeOffset LastReceivedAt,
    Guid? CurrentFlightId)
{
    /// <summary>Maps a state entity to the response shape.</summary>
    public static DroneStateResponse From(DroneState state) => new(
        state.DroneId,
        state.Version,
        state.OperationalStatus,
        state.ConnectivityStatus,
        state.Latitude,
        state.Longitude,
        state.AltitudeM,
        state.SpeedMps,
        state.HeadingDeg,
        state.BatteryPct,
        state.LastTelemetryAt,
        state.LastReceivedAt,
        state.CurrentFlightId);
}

/// <summary>The "DroneSummary / DroneDetail" shape: identity plus current state (null before the first telemetry).</summary>
public sealed record DroneResponse(
    Guid Id,
    string Name,
    string SerialNumber,
    string Model,
    double HomeLatitude,
    double HomeLongitude,
    DroneStateResponse? State)
{
    /// <summary>Maps a drone loaded with its <see cref="Drone.State"/>.</summary>
    public static DroneResponse From(Drone drone) => new(
        drone.Id,
        drone.Name,
        drone.SerialNumber,
        drone.Model,
        drone.HomeLatitude,
        drone.HomeLongitude,
        drone.State is null ? null : DroneStateResponse.From(drone.State));
}
