using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Features.Drones;

public sealed class DroneQueryService(DroneAccess access)
{
    public async Task<List<DroneResponse>> ListAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        var drones = await VisibleWithState(user)
            .OrderBy(d => d.Name)
            .ThenBy(d => d.Id)
            .ToListAsync(cancellationToken);

        return drones.ConvertAll(DroneResponse.From);
    }

    /// <returns><c>null</c> if the drone does not exist or the user may not see it — deliberately indistinguishable.</returns>
    public async Task<DroneResponse?> GetAsync(CurrentUser user, Guid droneId, CancellationToken cancellationToken)
    {
        var drone = await VisibleWithState(user)
            .Where(d => d.Id == droneId)
            .FirstOrDefaultAsync(cancellationToken);

        return drone is null ? null : DroneResponse.From(drone);
    }

    private IQueryable<Drone> VisibleWithState(CurrentUser user) =>
        access.VisibleDrones(user).AsNoTracking().Include(d => d.State);
}
