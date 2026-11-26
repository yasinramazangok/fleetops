namespace FleetOps.Api.Features.Auth;

/// <summary>JWT claim names, used both when issuing and when validating tokens.</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string TokenId = "jti";
}
