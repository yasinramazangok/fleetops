using System.Text.Json.Serialization;
using FleetOps.Api.Data;

namespace FleetOps.Api.Features.Telemetry;

public sealed record TelemetryMessage(
    Guid? MessageId,
    string? SerialNumber,
    DateTimeOffset? RecordedAt,
    double? Latitude,
    double? Longitude,
    double? AltitudeM,
    double? SpeedMps,
    double? HeadingDeg,
    int? BatteryPct,
    string? Status)
{
    public static readonly TimeSpan MaxFutureSkew = TimeSpan.FromSeconds(30);

    private static readonly HashSet<string> KnownStatuses = [.. Enum.GetNames<OperationalStatus>()];

    public Dictionary<string, string[]> Validate(DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();

        if (MessageId is null || MessageId == Guid.Empty)
        {
            errors["messageId"] = ["MessageId is required."];
        }

        if (string.IsNullOrWhiteSpace(SerialNumber))
        {
            errors["serialNumber"] = ["SerialNumber is required."];
        }

        if (RecordedAt is null)
        {
            errors["recordedAt"] = ["RecordedAt is required."];
        }
        else if (RecordedAt.Value > now + MaxFutureSkew)
        {
            errors["recordedAt"] = [$"RecordedAt must not be more than {MaxFutureSkew.TotalSeconds:0} seconds in the future."];
        }

        CheckRange(errors, "latitude", Latitude, -90, 90);
        CheckRange(errors, "longitude", Longitude, -180, 180);
        CheckRange(errors, "altitudeM", AltitudeM, double.MinValue, double.MaxValue);
        CheckRange(errors, "speedMps", SpeedMps, 0, double.MaxValue);
        CheckRange(errors, "headingDeg", HeadingDeg, 0, 360);
        CheckRange(errors, "batteryPct", BatteryPct, 0, 100);

        if (string.IsNullOrEmpty(Status))
        {
            errors["status"] = ["Status is required."];
        }
        else if (!KnownStatuses.Contains(Status))
        {
            errors["status"] = [$"Status must be one of: {string.Join(", ", KnownStatuses)}."];
        }

        return errors;
    }

    private static void CheckRange(Dictionary<string, string[]> errors, string field, double? value, double min, double max)
    {
        if (value is null)
        {
            errors[field] = [$"{field} is required."];
        }
        else if (value < min || value > max)
        {
            errors[field] = [max == double.MaxValue
                ? $"{field} must be at least {min}."
                : $"{field} must be between {min} and {max}."];
        }
    }
}

public enum TelemetryIngestResult
{
    [JsonStringEnumMemberName("accepted")]
    Accepted,

    [JsonStringEnumMemberName("duplicate")]
    Duplicate,

    /// <summary>Older than the current state: stored in history, current state unchanged.</summary>
    [JsonStringEnumMemberName("outOfOrder")]
    OutOfOrder,

    UnknownDrone,
}

public sealed record TelemetryIngestResponse(TelemetryIngestResult Result);
