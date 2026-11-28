using System.Security.Claims;
using FleetOps.Api.Features.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FleetOps.Api.Features.Flights;

public static class FlightEndpoints
{
    public static IEndpointRouteBuilder MapFlightEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/drones/{id:guid}/flights", ListForDroneAsync).RequireAuthorization();
        app.MapGet("/api/flights/{id:guid}/track", GetTrackAsync).RequireAuthorization();
        return app;
    }

    private static async Task<Results<Ok<List<FlightSummaryResponse>>, ValidationProblem, ProblemHttpResult>> ListForDroneAsync(
        Guid id, int? limit, ClaimsPrincipal principal, FlightQueryService queries, CancellationToken cancellationToken)
    {
        var user = CurrentUser.FromPrincipal(principal);
        if (user is null)
        {
            return InvalidToken();
        }

        var effectiveLimit = limit ?? FlightLimits.Default;
        if (effectiveLimit is < FlightLimits.Min or > FlightLimits.Max)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["limit"] = [$"limit must be between {FlightLimits.Min} and {FlightLimits.Max}."],
            });
        }

        var flights = await queries.ListForDroneAsync(user, id, effectiveLimit, cancellationToken);
        return flights is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Drone not found.")
            : TypedResults.Ok(flights);
    }

    private static async Task<Results<Ok<List<TrackPointResponse>>, ProblemHttpResult>> GetTrackAsync(
        Guid id, ClaimsPrincipal principal, FlightQueryService queries, CancellationToken cancellationToken)
    {
        var user = CurrentUser.FromPrincipal(principal);
        if (user is null)
        {
            return InvalidToken();
        }

        var track = await queries.GetTrackAsync(user, id, cancellationToken);
        return track is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Flight not found.")
            : TypedResults.Ok(track);
    }

    private static ProblemHttpResult InvalidToken() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid token claims.");
}
