using System.Text;
using FleetOps.Api.Data.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetOps.Api.Features.Auth;

/// <summary>A signed access token and its UTC expiry.</summary>
public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Issues HS256 JWTs for signed-in users (ADR-008).</summary>
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private static readonly JsonWebTokenHandler Handler = new();

    /// <summary>A token carrying the user's id, email, role and a unique token id, valid for <c>LifetimeHours</c>.</summary>
    public IssuedToken CreateToken(User user)
    {
        var jwt = options.Value;
        var now = timeProvider.GetUtcNow();
        // JWT "exp" has second precision; report exactly what the token contains.
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(now.AddHours(jwt.LifetimeHours).ToUnixTimeSeconds());

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [AuthClaims.Subject] = user.Id.ToString(),
                [AuthClaims.Email] = user.Email,
                [AuthClaims.Role] = user.Role.ToString(),
                [AuthClaims.TokenId] = Guid.NewGuid().ToString(),
            },
            SigningCredentials = new SigningCredentials(CreateSigningKey(jwt.SigningKey), SecurityAlgorithms.HmacSha256),
        };

        return new IssuedToken(Handler.CreateToken(descriptor), expiresAt);
    }

    /// <summary>The symmetric key from the configured secret; shared by issuing and validation so both use the same bytes.</summary>
    public static SymmetricSecurityKey CreateSigningKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));
}
