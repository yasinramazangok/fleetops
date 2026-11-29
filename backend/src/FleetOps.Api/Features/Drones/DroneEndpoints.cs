using System.Security.Claims;
using FleetOps.Api.Features.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FleetOps.Api.Features.Drones;

/// <summary>Thin endpoints of <c>/api/drones</c>; visibility is applied by <see cref="DroneQueryService"/>.</summary>
public static class DroneEndpoints
{
    /// <summary>Maps the list and detail endpoints; both require a signed-in user.</summary>
    public static IEndpointRouteBuilder MapDroneEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/drones").RequireAuthorization();

        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);

        return app;
    }

    /// <summary><c>GET /api/drones</c>: the drones the user may see, with their current state (the snapshot).</summary>
    private static async Task<Results<Ok<List<DroneResponse>>, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal principal, DroneQueryService queries, CancellationToken cancellationToken)
    {
        var user = CurrentUser.FromPrincipal(principal);
        if (user is null)
        {
            return InvalidToken();
        }

        return TypedResults.Ok(await queries.ListAsync(user, cancellationToken));
    }

    /// <summary><c>GET /api/drones/{id}</c>: <c>404</c> both for an unknown drone and for one the user may not see.</summary>
    private static async Task<Results<Ok<DroneResponse>, ProblemHttpResult>> GetAsync(
        Guid id, ClaimsPrincipal principal, DroneQueryService queries, CancellationToken cancellationToken)
    {
        var user = CurrentUser.FromPrincipal(principal);
        if (user is null)
        {
            return InvalidToken();
        }

        var drone = await queries.GetAsync(user, id, cancellationToken);
        return drone is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Drone not found.")
            : TypedResults.Ok(drone);
    }

    /// <summary><c>401</c> for a valid token whose subject or role claim cannot be read.</summary>
    private static ProblemHttpResult InvalidToken() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid token claims.");
}
