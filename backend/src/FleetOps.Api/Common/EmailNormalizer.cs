namespace FleetOps.Api.Common;

/// <summary>
/// Single normalization for user emails. Emails are stored normalized, so the unique index on
/// <c>users.email</c> enforces case-insensitive uniqueness and lookups can use it directly.
/// </summary>
public static class EmailNormalizer
{
    /// <summary>Trims and lower-cases an email (invariant culture); used on seed, login and lookup alike.</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
