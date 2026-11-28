namespace FleetOps.Api.Features.Connectivity;

/// <summary>Staleness thresholds (data-model.md "Connectivity (staleness)").</summary>
public sealed class ConnectivityOptions
{
    public const string SectionName = "Connectivity";

    /// <summary>How often the background check runs.</summary>
    public int CheckIntervalSeconds { get; set; } = 5;

    /// <summary>More than this many seconds since the last received message → <c>Stale</c>.</summary>
    public int StaleAfterSeconds { get; set; } = 10;

    /// <summary>More than this many seconds since the last received message → <c>Offline</c>.</summary>
    public int OfflineAfterSeconds { get; set; } = 60;
}
