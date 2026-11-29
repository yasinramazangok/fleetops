/// <summary>The low-battery scenario: a worn battery returns early once per flight, lands and recharges; a normal one never does.</summary>
public sealed class LowBatteryTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_worn_battery_returns_early_then_lands_and_recharges()
    {
        var drone = NewDrone(BatteryProfile.Worn);
        var previous = drone.Next(Start);
        var inFlightSince = (DateTimeOffset?)null;
        var earlyReturns = 0;
        var takeOffs = 0;

        for (var second = 1; second <= 900; second++)
        {
            var now = Start.AddSeconds(second);
            var message = drone.Next(now);

            Assert.InRange(message.BatteryPct, 1, 55); // never empty, never above the charge limit

            if (message.Status == nameof(FlightPhase.InFlight) && previous.Status != nameof(FlightPhase.InFlight))
            {
                inFlightSince = now;
            }

            if (drone.StartedLowBatteryReturn)
            {
                earlyReturns++;
                Assert.Equal(nameof(FlightPhase.Returning), message.Status);
                Assert.True(message.BatteryPct <= DroneSimulation.LowBatteryReturnPct, $"battery {message.BatteryPct}");
                Assert.NotNull(inFlightSince);
                Assert.True(now - inFlightSince.Value < TimeSpan.FromSeconds(60), "returned before the planned 60 s");
            }

            if (message.Status == nameof(FlightPhase.TakingOff) && previous.Status == nameof(FlightPhase.Idle))
            {
                takeOffs++;
                Assert.True(previous.BatteryPct >= 54, $"took off with {previous.BatteryPct} %"); // recharged first
            }

            previous = message;
        }

        Assert.True(earlyReturns >= 2, $"expected repeated early returns, got {earlyReturns}");
        Assert.True(takeOffs > earlyReturns, "the drone took off again after an early return");
    }

    [Fact]
    public void The_low_battery_return_is_reported_once_per_flight()
    {
        var drone = NewDrone(BatteryProfile.Worn);
        var flights = 0;
        var reports = 0;
        var previousStatus = nameof(FlightPhase.Idle);

        for (var second = 1; second <= 900; second++)
        {
            var status = drone.Next(Start.AddSeconds(second)).Status;
            if (status == nameof(FlightPhase.Returning) && previousStatus == nameof(FlightPhase.InFlight))
            {
                flights++;
            }

            if (drone.StartedLowBatteryReturn)
            {
                reports++;
            }

            previousStatus = status;
        }

        Assert.True(flights > 0);
        Assert.Equal(flights, reports);
    }

    [Fact]
    public void A_normal_battery_never_returns_early()
    {
        var drone = NewDrone(BatteryProfile.Normal);

        for (var second = 1; second <= 3600; second++)
        {
            var message = drone.Next(Start.AddSeconds(second));
            Assert.False(drone.StartedLowBatteryReturn, $"early return at {second} s with {message.BatteryPct} %");
        }
    }

    private static DroneSimulation NewDrone(BatteryProfile battery) =>
        new("FO-UAV-0003", 36.9035, 34.9000, Start, TimeSpan.Zero, battery);
}
