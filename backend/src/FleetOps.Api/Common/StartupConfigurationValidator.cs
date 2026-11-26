using System.Text;
using FleetOps.Api.Features.Auth;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Common;

/// <summary>
/// Fail-fast configuration checks (ADR-005), run after the host is built and before it serves requests.
/// Error messages name the setting, never its value.
/// </summary>
public static class StartupConfigurationValidator
{
    private const int MinimumSigningKeyBytes = 32; // 256 bits, the HS256 minimum
    private const string DevOnlyPrefix = "dev-only";

    public static void ValidateStartupConfiguration(this WebApplication app)
    {
        if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("FleetOps")))
        {
            throw new InvalidOperationException("Connection string 'ConnectionStrings:FleetOps' is not configured.");
        }

        var jwt = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        ValidateSigningKey(jwt.SigningKey, app.Environment);
    }

    private static void ValidateSigningKey(string signingKey, IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            throw new InvalidOperationException("Jwt:SigningKey is not configured.");
        }

        if (Encoding.UTF8.GetByteCount(signingKey) < MinimumSigningKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey must be at least {MinimumSigningKeyBytes} bytes ({MinimumSigningKeyBytes * 8} bits) for HS256.");
        }

        if (signingKey.StartsWith(DevOnlyPrefix, StringComparison.OrdinalIgnoreCase) && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is a dev-only key and cannot be used outside Development.");
        }
    }
}
