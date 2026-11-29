/// <summary>Fleet setup: UAV-05 joins 120 s late, the others start staggered, UAV-03's worn battery only with scenarios on.</summary>
public sealed class FleetTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Uav05_joins_120_seconds_late_idle_at_home_with_a_full_battery()
    {
        var fleet = Fleet.Create(Start, scenariosEnabled: true);
        var (late, joinsAt) = Single(fleet, "FO-UAV-0005");

        Assert.Equal(Start.AddSeconds(120), joinsAt);

        var first = late.Next(joinsAt.AddSeconds(2));
        Assert.Equal(nameof(FlightPhase.Idle), first.Status);
        Assert.Equal(100, first.BatteryPct);
        Assert.Equal(36.9070, first.Latitude, 1e-9);
        Assert.Equal(34.9020, first.Longitude, 1e-9);
    }

    [Fact]
    public void The_other_drones_join_at_start_with_staggered_take_offs()
    {
        var fleet = Fleet.Create(Start, scenariosEnabled: true);
        var onTime = fleet.Where(d => d.Simulation.SerialNumber != Fleet.LateJoinSerial).ToArray();

        Assert.Equal(4, onTime.Length);
        for (var index = 0; index < onTime.Length; index++)
        {
            var (simulation, joinsAt) = onTime[index];
            var takeOffAt = 10 + index * Fleet.StaggerSeconds;

            Assert.Equal(Start, joinsAt);
            Assert.Equal(nameof(FlightPhase.Idle), simulation.Next(Start.AddSeconds(takeOffAt - 1)).Status);
            Assert.Equal(nameof(FlightPhase.TakingOff), simulation.Next(Start.AddSeconds(takeOffAt + 1)).Status);
        }
    }

    [Theory]
    [InlineData(true, 55)]
    [InlineData(false, 100)]
    public void Uav03_has_a_worn_battery_only_with_scenarios_on(bool scenariosEnabled, int expectedBattery)
    {
        var fleet = Fleet.Create(Start, scenariosEnabled);
        var (simulation, _) = Single(fleet, Fleet.LowBatterySerial);

        Assert.Equal(expectedBattery, simulation.Next(Start.AddSeconds(1)).BatteryPct);
    }

    private static (DroneSimulation Simulation, DateTimeOffset JoinsAt) Single(
        (DroneSimulation Simulation, DateTimeOffset JoinsAt)[] fleet,
        string serial) =>
        fleet.Single(d => d.Simulation.SerialNumber == serial);
}
