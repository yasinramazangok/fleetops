namespace FleetOps.Api.Features.Drones;

/// <summary>
/// Pushes a committed drone state to the clients permitted to see the drone.
/// Keeps the services that change state independent of the push transport (ADR-007).
/// </summary>
public interface IDroneStateNotifier
{
    /// <summary>Pushes the state to every client permitted to see the drone (rule 9); called only after the change is committed.</summary>
    Task DroneStateChangedAsync(DroneStateResponse state);
}
