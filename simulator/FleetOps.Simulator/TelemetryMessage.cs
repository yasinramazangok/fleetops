// Body of POST /api/telemetry (api-contract.md §1). Serialized with web (camelCase) naming.
internal sealed record TelemetryMessage(
    Guid MessageId,
    string SerialNumber,
    DateTimeOffset RecordedAt,
    double Latitude,
    double Longitude,
    double AltitudeM,
    double SpeedMps,
    double HeadingDeg,
    int BatteryPct,
    string Status);
