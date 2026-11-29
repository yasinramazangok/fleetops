using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Features.Drones;

/// <summary>Read-only drone queries, always filtered by <see cref="DroneAccess"/> in the database.</summary>
public sealed class DroneQueryService(DroneAccess access)
{
    /// <summary>The visible drones with their state, ordered by name (id as tie-breaker for a stable order).</summary>
    public async Task<List<DroneResponse>> ListAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        var drones = await VisibleWithState(user)
            .OrderBy(d => d.Name)
            .ThenBy(d => d.Id)
            .ToListAsync(cancellationToken);

        return drones.ConvertAll(DroneResponse.From);
    }

    /// <summary>One visible drone with its state.</summary>
    /// <returns><c>null</c> if the drone does not exist or the user may not see it — deliberately indistinguishable.</returns>
    public async Task<DroneResponse?> GetAsync(CurrentUser user, Guid droneId, CancellationToken cancellationToken)
    {
        var drone = await VisibleWithState(user)
            .Where(d => d.Id == droneId)
            .FirstOrDefaultAsync(cancellationToken);

        return drone is null ? null : DroneResponse.From(drone);
    }

    /// <summary>The access-filtered, untracked drone query including the state row.</summary>
    private IQueryable<Drone> VisibleWithState(CurrentUser user) =>
        access.VisibleDrones(user).AsNoTracking().Include(d => d.State);
}
