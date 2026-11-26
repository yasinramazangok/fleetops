using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;

namespace FleetOps.Api.Features.Auth;

public sealed record LoginRequest(string? Email, string? Password)
{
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

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

public sealed record UserResponse(Guid Id, string Email, string DisplayName, UserRole Role)
{
    public static UserResponse From(User user) => new(user.Id, user.Email, user.DisplayName, user.Role);
}
