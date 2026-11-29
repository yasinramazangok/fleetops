using System.Text.Json.Serialization;
using FleetOps.Api.Data;

namespace FleetOps.Api.Features.Telemetry;

/// <summary>
/// Body of <c>POST /api/telemetry</c> (api-contract.md). Every field is nullable so that a missing value is
/// reported by <see cref="Validate"/> as a field error instead of failing binding.
/// </summary>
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

    /// <summary>
    /// Rule 2 (data-model.md): required fields, coordinate/speed/heading/battery ranges, a known status, and a
    /// device time at most 30 s ahead of <paramref name="now"/>. Returns field errors; empty if valid.
    /// </summary>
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

    /// <summary>Adds a "required" or "out of range" error for the field; <c>double.MaxValue</c> as max means no upper bound.</summary>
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

/// <summary>Outcome of ingesting one message; serialized in camelCase in the <c>200</c> response.</summary>
public enum TelemetryIngestResult
{
    /// <summary>In order: stored, current state updated and broadcast.</summary>
    [JsonStringEnumMemberName("accepted")]
    Accepted,

    /// <summary>Already stored (same drone and message id): nothing changed, still a success (rule 4).</summary>
    [JsonStringEnumMemberName("duplicate")]
    Duplicate,

    /// <summary>Older than the current state: stored in history, current state unchanged.</summary>
    [JsonStringEnumMemberName("outOfOrder")]
    OutOfOrder,

    /// <summary>The serial number is not registered; mapped to <c>422</c>, never serialized (rule 3).</summary>
    UnknownDrone,
}

/// <summary>The <c>200</c> body of <c>POST /api/telemetry</c>.</summary>
public sealed record TelemetryIngestResponse(TelemetryIngestResult Result);
