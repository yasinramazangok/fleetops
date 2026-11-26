using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FleetOps.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/login", LoginAsync).AllowAnonymous();
        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();

        return app;
    }

    private static async Task<Results<Ok<LoginResponse>, ValidationProblem, ProblemHttpResult>> LoginAsync(
        LoginRequest request, LoginService loginService, CancellationToken cancellationToken)
    {
        var errors = request.Validate();
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var response = await loginService.LoginAsync(request.Email!, request.Password!, cancellationToken);
        return response is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.")
            : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal, LoginService loginService, CancellationToken cancellationToken)
    {
        var user = Guid.TryParse(principal.FindFirstValue(AuthClaims.Subject), out var userId)
            ? await loginService.GetUserAsync(userId, cancellationToken)
            : null;

        return user is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "User no longer exists.")
            : TypedResults.Ok(user);
    }
}
