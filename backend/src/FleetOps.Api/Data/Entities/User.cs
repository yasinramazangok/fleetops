namespace FleetOps.Api.Data.Entities;

/// <summary>A user who signs in to the mobile app, as Admin or Operator.</summary>
public class User
{
    public Guid Id { get; set; }

    /// <summary>Stored normalized (trimmed, lower-case), so the unique index is case-insensitive.</summary>
    public required string Email { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>ASP.NET Core Identity password hash; the password itself is never stored.</summary>
    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<DroneAssignment> Assignments { get; set; } = [];
}
