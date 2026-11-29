using FleetOps.Api.Realtime;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FleetOps.Api.Features.Auth;

/// <summary>Registers the Auth feature: options, token and login services, JWT bearer authentication.</summary>
public static class AuthServiceCollectionExtensions
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>
    /// JWT bearer validation (ADR-008): issuer, audience, lifetime and HS256 signature are all checked; claim
    /// names are kept as issued. The hub additionally reads the token from the query string.
    /// </summary>
    public static IServiceCollection AddAuthFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<TokenService>();
        services.AddScoped<LoginService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                // Keep "sub", "email", "role" as issued instead of mapping them to WS-* claim URIs.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = TokenService.CreateSigningKey(jwt.SigningKey),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = ClockSkew,
                    NameClaimType = AuthClaims.Subject,
                    RoleClaimType = AuthClaims.Role,
                };
                bearer.Events = new JwtBearerEvents { OnMessageReceived = ReadHubAccessToken };
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// WebSocket clients cannot send headers, so the hub accepts the token from the <c>access_token</c>
    /// query string (ADR-007). Only on the hub path; every other endpoint requires the Authorization header.
    /// </summary>
    private static Task ReadHubAccessToken(MessageReceivedContext context)
    {
        if (context.Request.Path.StartsWithSegments(FleetHub.Path))
        {
            var token = context.Request.Query["access_token"].ToString();
            if (!string.IsNullOrEmpty(token))
            {
                context.Token = token;
            }
        }

        return Task.CompletedTask;
    }
}
