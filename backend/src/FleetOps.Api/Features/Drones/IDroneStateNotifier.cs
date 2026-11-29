namespace FleetOps.Api.Features.Drones;

/// <summary>
/// Pushes a committed drone state to the clients permitted to see the drone.
/// Keeps the services that change state independent of the push transport (ADR-007).
/// </summary>
public interface IDroneStateNotifier
{
    Task DroneStateChangedAsync(DroneStateResponse state);
}
