namespace FleetOps.Api.Features.Telemetry;

/// <summary>Field-gateway settings from the <c>Gateway</c> configuration section (ADR-005, ADR-008).</summary>
public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    /// <summary>Shared key the field gateway sends in <c>X-Gateway-Key</c>.</summary>
    public string Key { get; set; } = string.Empty;
}
