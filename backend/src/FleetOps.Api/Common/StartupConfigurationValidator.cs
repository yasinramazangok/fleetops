using System.Text;
using FleetOps.Api.Features.Auth;
using FleetOps.Api.Features.Connectivity;
using FleetOps.Api.Features.Telemetry;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Common;

/// <summary>
/// Fail-fast configuration checks (ADR-005), run after the host is built and before it serves requests.
/// Error messages name the setting, never its value.
/// </summary>
public static class StartupConfigurationValidator
{
    private const int MinimumSecretBytes = 32; // 256 bits, the HS256 minimum; applied to the gateway key too
    private const string DevOnlyPrefix = "dev-only";

    /// <summary>
    /// Throws if the connection string is missing, the JWT signing key or gateway key is missing, too short or a
    /// dev-only key outside Development, or the connectivity thresholds are inconsistent.
    /// </summary>
    public static void ValidateStartupConfiguration(this WebApplication app)
    {
        if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("FleetOps")))
        {
            throw new InvalidOperationException("Connection string 'ConnectionStrings:FleetOps' is not configured.");
        }

        var jwt = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        ValidateSecret($"{JwtOptions.SectionName}:{nameof(JwtOptions.SigningKey)}", jwt.SigningKey, app.Environment);

        var gateway = app.Services.GetRequiredService<IOptions<GatewayOptions>>().Value;
        ValidateSecret($"{GatewayOptions.SectionName}:{nameof(GatewayOptions.Key)}", gateway.Key, app.Environment);

        ValidateConnectivity(app.Services.GetRequiredService<IOptions<ConnectivityOptions>>().Value);
    }

    /// <summary>The check interval must be positive and 0 &lt; Stale threshold &lt; Offline threshold (data-model.md, Connectivity).</summary>
    private static void ValidateConnectivity(ConnectivityOptions options)
    {
        const string section = ConnectivityOptions.SectionName;

        if (options.CheckIntervalSeconds <= 0)
        {
            throw new InvalidOperationException(
                $"{section}:{nameof(ConnectivityOptions.CheckIntervalSeconds)} must be greater than 0.");
        }

        if (options.StaleAfterSeconds <= 0 || options.StaleAfterSeconds >= options.OfflineAfterSeconds)
        {
            throw new InvalidOperationException(
                $"{section}:{nameof(ConnectivityOptions.StaleAfterSeconds)} must be greater than 0 and less than " +
                $"{section}:{nameof(ConnectivityOptions.OfflineAfterSeconds)}.");
        }
    }

    /// <summary>A secret must be set, at least 32 bytes, and not a <c>dev-only</c> value outside Development (ADR-005).</summary>
    private static void ValidateSecret(string settingName, string value, IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{settingName} is not configured.");
        }

        if (Encoding.UTF8.GetByteCount(value) < MinimumSecretBytes)
        {
            throw new InvalidOperationException(
                $"{settingName} must be at least {MinimumSecretBytes} bytes ({MinimumSecretBytes * 8} bits).");
        }

        if (value.StartsWith(DevOnlyPrefix, StringComparison.OrdinalIgnoreCase) && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{settingName} is a dev-only key and cannot be used outside Development.");
        }
    }
}
