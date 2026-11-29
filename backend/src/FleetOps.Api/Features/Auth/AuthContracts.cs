using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;

namespace FleetOps.Api.Features.Auth;

/// <summary>Body of <c>POST /api/auth/login</c>; fields are nullable so missing values reach <see cref="Validate"/>.</summary>
public sealed record LoginRequest(string? Email, string? Password)
{
    /// <summary>Field errors keyed by lower-case field name, for a <c>400</c> ValidationProblem; empty if valid.</summary>
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(Email))
        {
            errors[nameof(Email).ToLowerInvariant()] = ["Email is required."];
        }

        if (string.IsNullOrEmpty(Password))
        {
            errors[nameof(Password).ToLowerInvariant()] = ["Password is required."];
        }

        return errors;
    }
}

/// <summary>A successful login: the bearer token, its UTC expiry and the signed-in user.</summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

/// <summary>The public view of a user; never includes the password hash.</summary>
public sealed record UserResponse(Guid Id, string Email, string DisplayName, UserRole Role)
{
    /// <summary>Maps a user entity to its response.</summary>
    public static UserResponse From(User user) => new(user.Id, user.Email, user.DisplayName, user.Role);
}
