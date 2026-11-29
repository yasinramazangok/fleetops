using FleetOps.Api.Data;
using FleetOps.Api.Features.Auth;
using FleetOps.Api.Features.Drones;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Realtime;

/// <summary>Server → client events (api-contract.md §3).</summary>
public interface IFleetClient
{
    /// <summary>A drone's new state; clients apply it only if its version is higher than the one they hold.</summary>
    Task DroneStateChanged(DroneStateResponse state);
}

/// <summary>Group names. Membership is managed by the server only.</summary>
public static class FleetGroups
{
    public const string Admins = "admins";

    /// <summary>The group of one drone, joined by the operators assigned to it.</summary>
    public static string Drone(Guid droneId) => $"drone:{droneId}";
}

/// <summary>
/// Push-only hub: it has no client-callable methods, so clients cannot join or leave groups.
/// On connect the connection is placed in the groups the user may see, using the single access rule.
/// Admins join only <see cref="FleetGroups.Admins"/>: every broadcast also targets that group, and joining the
/// per-drone groups as well would deliver each event twice.
/// </summary>
public sealed class FleetHub(DroneAccess droneAccess) : Hub<IFleetClient>
{
    public const string Path = "/hubs/fleet";

    /// <summary>
    /// Aborts a connection without readable claims; otherwise joins the admins group or the groups of the visible
    /// drones (set once per connection), then sends the current states.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var user = Context.User is null ? null : CurrentUser.FromPrincipal(Context.User);
        if (user is null)
        {
            Context.Abort();
            return;
        }

        var cancellationToken = Context.ConnectionAborted;

        if (user.Role == UserRole.Admin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, FleetGroups.Admins, cancellationToken);
        }
        else
        {
            var droneIds = await droneAccess.VisibleDrones(user)
                .Select(d => d.Id)
                .ToListAsync(cancellationToken);

            foreach (var droneId in droneIds)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, FleetGroups.Drone(droneId), cancellationToken);
            }
        }

        await SendCurrentStatesAsync(user, cancellationToken);
        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Sends the caller the current state of every visible drone that has one. The client's <c>StartAsync</c>
    /// completes before the groups are joined, so a change committed in between would otherwise not be pushed.
    /// Reading the states only after joining closes that gap: anything committed later arrives through the groups.
    /// Overlap with the REST snapshot or a group event is harmless; the client keeps the highest version.
    /// </summary>
    private async Task SendCurrentStatesAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        var states = await droneAccess.VisibleDrones(user)
            .Where(d => d.State != null)
            .Select(d => d.State!)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var state in states)
        {
            await Clients.Caller.DroneStateChanged(DroneStateResponse.From(state));
        }
    }
}
