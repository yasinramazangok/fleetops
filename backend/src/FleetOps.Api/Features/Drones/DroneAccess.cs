using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using FleetOps.Api.Features.Auth;

namespace FleetOps.Api.Features.Drones;

/// <summary>
/// The single drone visibility rule (ADR-008): Admin sees all drones, Operator sees assigned drones only.
/// Returns a query so the filter runs in the database. Used by every REST query and by the SignalR hub.
/// </summary>
public sealed class DroneAccess(AppDbContext db)
{
    /// <summary>The drones this user may see, as a query for callers to compose; an unknown role sees nothing.</summary>
    public IQueryable<Drone> VisibleDrones(CurrentUser user) => user.Role switch
    {
        UserRole.Admin => db.Drones,
        UserRole.Operator => db.Drones.Where(d => d.Assignments.Any(a => a.UserId == user.Id)),
        _ => db.Drones.Where(_ => false),
    };
}
