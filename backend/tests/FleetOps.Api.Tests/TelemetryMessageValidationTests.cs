using FleetOps.Api.Features.Telemetry;

namespace FleetOps.Api.Tests;

/// <summary>Unit tests of <c>TelemetryMessage.Validate</c> (data-model.md rule 2), no host or database.</summary>
public sealed class TelemetryMessageValidationTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    private static TelemetryMessage ValidMessage() => new(
        MessageId: Guid.NewGuid(),
        SerialNumber: "FO-UAV-0001",
        RecordedAt: FixedNow,
        Latitude: 36.9005,
        Longitude: 34.9008,
        AltitudeM: 42.5,
        SpeedMps: 8.3,
        HeadingDeg: 270,
        BatteryPct: 81,
        Status: "InFlight");

    [Fact]
    public void Valid_message_has_no_errors()
    {
        Assert.Empty(ValidMessage().Validate(FixedNow));
    }

    [Fact]
    public void RecordedAt_31_seconds_in_the_future_is_rejected()
    {
        var errors = (ValidMessage() with { RecordedAt = FixedNow.AddSeconds(31) }).Validate(FixedNow);

        Assert.Equal(["recordedAt"], errors.Keys);
    }

    [Fact]
    public void RecordedAt_exactly_30_seconds_in_the_future_is_accepted()
    {
        var errors = (ValidMessage() with { RecordedAt = FixedNow.AddSeconds(30) }).Validate(FixedNow);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("Flying")]
    public void Unknown_status_is_rejected(string status)
    {
        var errors = (ValidMessage() with { Status = status }).Validate(FixedNow);

        Assert.Equal(["status"], errors.Keys);
    }

    [Fact]
    public void Latitude_out_of_range_is_rejected()
    {
        var errors = (ValidMessage() with { Latitude = 91 }).Validate(FixedNow);

        Assert.Equal(["latitude"], errors.Keys);
    }
}
