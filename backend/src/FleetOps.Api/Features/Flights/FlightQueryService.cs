using FleetOps.Api.Data;
using FleetOps.Api.Features.Auth;
using FleetOps.Api.Features.Drones;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Features.Flights;

/// <summary>Read-only flight queries; the drone is checked against <see cref="DroneAccess"/> first, in the database.</summary>
public sealed class FlightQueryService(DroneAccess access, AppDbContext db)
{
    /// <summary>The latest <paramref name="limit"/> flights of a visible drone.</summary>
    /// <returns>
    /// Flights newest first, in-progress ones included; <c>null</c> if the drone does not exist or the user
    /// may not see it — deliberately indistinguishable.
    /// </returns>
    public async Task<List<FlightSummaryResponse>?> ListForDroneAsync(
        CurrentUser user, Guid droneId, int limit, CancellationToken cancellationToken)
    {
        if (!await access.VisibleDrones(user).AnyAsync(d => d.Id == droneId, cancellationToken))
        {
            return null;
        }

        var flights = await db.Flights
            .AsNoTracking()
            .Where(f => f.DroneId == droneId)
            .OrderByDescending(f => f.StartedAt)
            .ThenByDescending(f => f.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return flights.ConvertAll(FlightSummaryResponse.From);
    }

    /// <summary>The track of a flight of a visible drone.</summary>
    /// <returns>
    /// All telemetry records linked to the flight (late points included), ordered by device time;
    /// <c>null</c> if the flight does not exist or belongs to a drone the user may not see.
    /// </returns>
    public async Task<List<TrackPointResponse>?> GetTrackAsync(
        CurrentUser user, Guid flightId, CancellationToken cancellationToken)
    {
        var visible = await access.VisibleDrones(user)
            .SelectMany(d => d.Flights)
            .AnyAsync(f => f.Id == flightId, cancellationToken);

        if (!visible)
        {
            return null;
        }

        return await db.TelemetryRecords
            .AsNoTracking()
            .Where(t => t.FlightId == flightId)
            .OrderBy(t => t.RecordedAt)
            .ThenBy(t => t.Id)
            .Select(t => new TrackPointResponse(
                t.RecordedAt,
                t.Latitude,
                t.Longitude,
                t.AltitudeM,
                t.SpeedMps,
                t.BatteryPct,
                t.OperationalStatus))
            .ToListAsync(cancellationToken);
    }
}
