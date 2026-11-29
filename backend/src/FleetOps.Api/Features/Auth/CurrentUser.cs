using System.Security.Claims;
using FleetOps.Api.Data;

namespace FleetOps.Api.Features.Auth;

/// <summary>The authenticated user as read from the JWT claims.</summary>
public sealed record CurrentUser(Guid Id, UserRole Role)
{
    /// <summary>Reads the user id and role from the token's <c>sub</c> and <c>role</c> claims.</summary>
    /// <returns><c>null</c> if the subject or role claim is missing or invalid.</returns>
    public static CurrentUser? FromPrincipal(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(AuthClaims.Subject), out var id)
        && Enum.TryParse<UserRole>(principal.FindFirstValue(AuthClaims.Role), ignoreCase: false, out var role)
        && Enum.IsDefined(role)
            ? new CurrentUser(id, role)
            : null;
}
