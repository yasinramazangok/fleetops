/// <summary>The simulated drones, when each one starts sending, and which one has a worn battery.</summary>
internal static class Fleet
{
    // Extra initial idle per drone index, so the drones are in different phases.
    public const int StaggerSeconds = 25;

    // This drone sends nothing until the delay has passed, then starts its normal cycle:
    // it demonstrates a newly registered drone coming online (no state until its first message).
    public const string LateJoinSerial = "FO-UAV-0005";
    public const int LateJoinDelaySeconds = 120;

    // With scenarios on, this drone has a worn battery and returns early on low battery.
    public const string LowBatterySerial = "FO-UAV-0003";

    // Copy of the drones in DevelopmentSeeder (serial, home point); the simulator must not reference
    // backend code, so keep this in sync by hand.
    public static readonly IReadOnlyList<(string Serial, double HomeLatitude, double HomeLongitude)> Drones =
    [
        ("FO-UAV-0001", 36.9000, 34.9000),
        ("FO-UAV-0002", 36.9000, 34.9040),
        ("FO-UAV-0003", 36.9035, 34.9000),
        ("FO-UAV-0004", 36.9035, 34.9040),
        ("FO-UAV-0005", 36.9070, 34.9020),
    ];

    /// <summary>
    /// One simulation per drone in fleet order, with its join time: staggered starts, FO-UAV-0005 joining after
    /// 120 s, and the worn battery for FO-UAV-0003 only when scenarios are on.
    /// </summary>
    public static (DroneSimulation Simulation, DateTimeOffset JoinsAt)[] Create(
        DateTimeOffset startedAt,
        bool scenariosEnabled)
    {
        var lateJoinAt = startedAt.AddSeconds(LateJoinDelaySeconds);

        return Drones
            .Select((drone, index) =>
            {
                // A late joiner's clock starts when it joins, so it begins Idle at home with no extra stagger.
                var isLate = drone.Serial == LateJoinSerial;
                var joinsAt = isLate ? lateJoinAt : startedAt;
                var stagger = isLate ? TimeSpan.Zero : TimeSpan.FromSeconds(index * StaggerSeconds);
                var battery = scenariosEnabled && drone.Serial == LowBatterySerial
                    ? BatteryProfile.Worn
                    : BatteryProfile.Normal;
                var simulation = new DroneSimulation(
                    drone.Serial, drone.HomeLatitude, drone.HomeLongitude, joinsAt, stagger, battery);
                return (simulation, joinsAt);
            })
            .ToArray();
    }
}
