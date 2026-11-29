namespace FleetOps.Api.Features.Drones;

/// <summary>
/// Pushes a committed drone state to the clients permitted to see the drone.
/// Keeps the services that change state independent of the push transport (ADR-007).
/// </summary>
public interface IDroneStateNotifier
{
    /// <summary>Sends the state to the drone's group; called only after the change is committed.</summary>
    Task DroneStateChangedAsync(DroneStateResponse state);
}
