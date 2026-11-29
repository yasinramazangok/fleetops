using FleetOps.Api.Features.Drones;
using Microsoft.AspNetCore.SignalR;

namespace FleetOps.Api.Realtime;

/// <summary>Sends <c>DroneStateChanged</c> to the drone's group (assigned operators) and to admins.</summary>
public sealed class SignalRDroneStateNotifier(IHubContext<FleetHub, IFleetClient> hub) : IDroneStateNotifier
{
    /// <summary>One send to both groups; no connection is in both (admins join only the admins group), so none gets it twice.</summary>
    public Task DroneStateChangedAsync(DroneStateResponse state) =>
        hub.Clients.Groups([FleetGroups.Drone(state.DroneId), FleetGroups.Admins]).DroneStateChanged(state);
}
