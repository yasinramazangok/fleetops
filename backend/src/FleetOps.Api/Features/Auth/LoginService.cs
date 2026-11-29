using FleetOps.Api.Common;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Features.Auth;

/// <summary>Checks credentials and issues tokens; reads users for <c>/api/auth/me</c>.</summary>
public sealed class LoginService(AppDbContext db, TokenService tokenService, ILogger<LoginService> logger)
{
    private static readonly PasswordHasher<User> Hasher = new();

    // Used to verify against when the email is unknown, so both failure paths cost the same.
    private static readonly User DummyUser = new()
    {
        Email = string.Empty,
        DisplayName = string.Empty,
        PasswordHash = string.Empty,
    };
    private static readonly string DummyPasswordHash = Hasher.HashPassword(DummyUser, Guid.NewGuid().ToString());

    /// <summary>
    /// Verifies the password against the stored hash (rehashing it if the hasher asks to) and issues a token.
    /// Unknown email and wrong password take the same time and give the same result, so emails cannot be probed.
    /// </summary>
    /// <returns>The login response, or <c>null</c> if the credentials are invalid (unknown email or wrong password).</returns>
    public async Task<LoginResponse?> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null)
        {
            Hasher.VerifyHashedPassword(DummyUser, DummyPasswordHash, password);
            logger.LogInformation("Login failed.");
            return null;
        }

        var verification = Hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            logger.LogInformation("Login failed.");
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = Hasher.HashPassword(user, password);
            await db.SaveChangesAsync(cancellationToken);
        }

        var token = tokenService.CreateToken(user);
        logger.LogInformation("User {UserId} logged in.", user.Id);

        return new LoginResponse(token.AccessToken, token.ExpiresAt, UserResponse.From(user));
    }

    /// <summary>The user with this id, or <c>null</c> if it no longer exists.</summary>
    public Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserResponse(u.Id, u.Email, u.DisplayName, u.Role))
            .SingleOrDefaultAsync(cancellationToken);
}
