/// <summary>The flight model: phase order, valid value ranges, and the same result for one long gap as for small steps.</summary>
public sealed class DroneSimulationTests
{
    private const double HomeLatitude = 36.9;
    private const double HomeLongitude = 34.9;
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Phases_follow_the_flight_cycle_in_order()
    {
        var drone = NewDrone();
        var phases = new List<FlightPhase> { FlightPhase.Idle };

        for (var second = 1; second <= 600; second++)
        {
            var phase = Enum.Parse<FlightPhase>(drone.Next(Start.AddSeconds(second)).Status);
            if (phase != phases[^1])
            {
                phases.Add(phase);
            }
        }

        Assert.True(phases.Count >= 11, $"expected at least two full cycles, got {string.Join(" → ", phases)}");
        for (var i = 1; i < phases.Count; i++)
        {
            Assert.Equal(PhaseAfter(phases[i - 1]), phases[i]);
        }
    }

    [Fact]
    public void Every_message_stays_within_valid_ranges()
    {
        var drone = NewDrone();

        for (var second = 1; second <= 600; second++)
        {
            var message = drone.Next(Start.AddSeconds(second));

            Assert.InRange(message.Latitude, -90, 90);
            Assert.InRange(message.Longitude, -180, 180);
            Assert.InRange(message.Latitude, HomeLatitude - 0.01, HomeLatitude + 0.01);
            Assert.InRange(message.Longitude, HomeLongitude - 0.01, HomeLongitude + 0.01);
            Assert.True(message.HeadingDeg is >= 0 and < 360, $"heading {message.HeadingDeg}");
            Assert.InRange(message.BatteryPct, 0, 100);
            Assert.True(message.SpeedMps >= 0, $"speed {message.SpeedMps}");
            Assert.InRange(message.AltitudeM, 0, 30);

            if (message.Status == nameof(FlightPhase.Idle))
            {
                Assert.Equal(0, message.AltitudeM);
                Assert.Equal(0, message.SpeedMps);
            }
        }
    }

    [Theory]
    [InlineData(37)]
    [InlineData(250)]
    [InlineData(1000)]
    [InlineData(3333)]
    public void A_long_gap_passes_through_every_phase_like_small_steps(int gapSeconds)
    {
        var stepped = NewDrone();
        TelemetryMessage expected = stepped.Next(Start);
        for (var second = 1; second <= gapSeconds; second++)
        {
            expected = stepped.Next(Start.AddSeconds(second));
        }

        var jumped = NewDrone();
        var actual = jumped.Next(Start.AddSeconds(gapSeconds));

        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.Latitude, actual.Latitude, 1e-7);
        Assert.Equal(expected.Longitude, actual.Longitude, 1e-7);
        Assert.Equal(expected.AltitudeM, actual.AltitudeM, 1e-6);
        Assert.InRange(actual.BatteryPct, expected.BatteryPct - 1, expected.BatteryPct + 1);
        Assert.InRange(actual.BatteryPct, 0, 100);
    }

    private static DroneSimulation NewDrone() =>
        new("FO-UAV-0001", HomeLatitude, HomeLongitude, Start, TimeSpan.Zero, BatteryProfile.Normal);

    private static FlightPhase PhaseAfter(FlightPhase phase) => phase switch
    {
        FlightPhase.Idle => FlightPhase.TakingOff,
        FlightPhase.TakingOff => FlightPhase.InFlight,
        FlightPhase.InFlight => FlightPhase.Returning,
        FlightPhase.Returning => FlightPhase.Landing,
        FlightPhase.Landing => FlightPhase.Idle,
        _ => throw new ArgumentOutOfRangeException(nameof(phase)),
    };
}
