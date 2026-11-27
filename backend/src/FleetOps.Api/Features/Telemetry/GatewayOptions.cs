namespace FleetOps.Api.Features.Telemetry;

public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    /// <summary>Shared key the field gateway sends in <c>X-Gateway-Key</c>.</summary>
    public string Key { get; set; } = string.Empty;
}
