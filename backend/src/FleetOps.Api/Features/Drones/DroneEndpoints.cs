using System.Security.Claims;
using FleetOps.Api.Features.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FleetOps.Api.Features.Drones;

public static class DroneEndpoints
{
    public static IEndpointRouteBuilder MapDroneEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/drones").RequireAuthorization();

        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);

        return app;
    }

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

    private static ProblemHttpResult InvalidToken() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid token claims.");
}
