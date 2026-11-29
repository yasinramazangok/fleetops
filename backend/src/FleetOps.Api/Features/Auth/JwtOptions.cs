namespace FleetOps.Api.Features.Auth;

/// <summary>JWT settings from the <c>Jwt</c> configuration section (ADR-005, ADR-008).</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>HS256 signing key; at least 32 bytes. Comes from configuration (env: Jwt__SigningKey).</summary>
    public string SigningKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = "fleetops";
    public string Audience { get; set; } = "fleetops-mobile";
    public int LifetimeHours { get; set; } = 8;
}
