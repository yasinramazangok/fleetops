/// <summary>One message to send, with an optional scenario tag for the output line.</summary>
internal sealed record Outgoing(TelemetryMessage Message, string? Tag);

/// <summary>What to send for one drone in one tick, in order, and an optional scenario event to print.</summary>
internal sealed record TickPlan(IReadOnlyList<Outgoing> Sends, string? Event);

/// <summary>
/// Decides, per drone and tick, which network scenario happens: signal loss, out-of-order or duplicate.
/// Free of I/O and deterministic. Signal loss follows a fixed schedule, so it reliably shows up in a demo.
/// Out-of-order and duplicate come from one <see cref="Random"/> seeded from the seed. Every call draws the
/// same number of values, so the same seed and the same calls give the same decisions in the same order.
/// </summary>
internal sealed class ScenarioDirector
{
    // Per drone and tick (one message every ~2 s each). With 5 drones: about 1.5 duplicates and
    // 1.5 late messages a minute.
    public const double OutOfOrderChance = 0.01;
    public const double DuplicateChance = 0.01;

    // Signal-loss schedule: the first gap starts this long after the simulator starts, the next ones follow
    // at a fixed interval, each for the next joined drone in fleet order. The interval is longer than a gap,
    // so there is only ever one drone without signal.
    public static readonly TimeSpan FirstSignalLossAfter = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan SignalLossInterval = TimeSpan.FromMinutes(3);

    // Longer than the 10 s Stale threshold, shorter than the 60 s Offline threshold.
    public static readonly TimeSpan SignalLossDuration = TimeSpan.FromSeconds(20);

    private readonly Random _random;
    private readonly bool _enabled;
    private readonly IReadOnlyList<(string Serial, DateTimeOffset JoinsAt)> _fleet;
    private readonly Dictionary<string, DroneScenarioState> _drones = [];

    private DateTimeOffset _nextSignalLossAt;
    private int _nextSignalLossIndex;
    private string? _signalLossTarget; // the drone whose gap is due, until it starts

    /// <summary>Seeds the random source; the first signal-loss gap is due 60 s after <paramref name="startedAt"/>.</summary>
    /// <param name="fleet">Every drone in fleet order with the time it starts sending; sets the signal-loss rotation.</param>
    public ScenarioDirector(
        int seed,
        bool enabled,
        DateTimeOffset startedAt,
        IReadOnlyList<(string Serial, DateTimeOffset JoinsAt)> fleet)
    {
        _random = new Random(seed);
        _enabled = enabled;
        _fleet = fleet;
        _nextSignalLossAt = startedAt + FirstSignalLossAfter;
    }

    /// <summary>
    /// Decides what this drone sends this tick: nothing during its signal-loss gap, a held-back message after the
    /// next one (out-of-order), the same message twice (duplicate), or just the current one.
    /// </summary>
    public TickPlan Plan(TelemetryMessage current, DateTimeOffset now)
    {
        // Always draw, whatever happens below, so later decisions do not depend on this drone's state.
        var outOfOrderDraw = _random.NextDouble();
        var duplicateDraw = _random.NextDouble();

        if (!_enabled)
        {
            return Send(current);
        }

        var drone = StateOf(current.SerialNumber);

        if (drone.SignalLostUntil is { } lostUntil)
        {
            if (now < lostUntil)
            {
                return new TickPlan([], null);
            }

            drone.SignalLostUntil = null;
            return Send(current, "[signal back]");
        }

        if (_signalLossTarget is null && now >= _nextSignalLossAt)
        {
            _signalLossTarget = NextSignalLossTarget(_nextSignalLossAt);
            _nextSignalLossAt += SignalLossInterval;
        }

        if (_signalLossTarget == current.SerialNumber)
        {
            _signalLossTarget = null;
            drone.SignalLostUntil = now + SignalLossDuration;
            drone.Held = null; // lost with the signal
            return new TickPlan([], $"[signal lost {SignalLossDuration.TotalSeconds:0} s]");
        }

        if (drone.Held is { } held)
        {
            drone.Held = null;
            return new TickPlan([new Outgoing(current, null), new Outgoing(held, "[late]")], null);
        }

        if (outOfOrderDraw < OutOfOrderChance)
        {
            drone.Held = current;
            return new TickPlan([], "[held back]");
        }

        if (duplicateDraw < DuplicateChance)
        {
            return new TickPlan([new Outgoing(current, null), new Outgoing(current, "[duplicate]")], null);
        }

        return Send(current);
    }

    // The next drone in fleet order, from where the rotation stopped, that has joined by the time the gap is due.
    private string? NextSignalLossTarget(DateTimeOffset dueAt)
    {
        for (var offset = 0; offset < _fleet.Count; offset++)
        {
            var index = (_nextSignalLossIndex + offset) % _fleet.Count;
            if (_fleet[index].JoinsAt <= dueAt)
            {
                _nextSignalLossIndex = (index + 1) % _fleet.Count;
                return _fleet[index].Serial;
            }
        }

        return null;
    }

    /// <summary>A plan that sends just this message, optionally tagged.</summary>
    private static TickPlan Send(TelemetryMessage message, string? tag = null) =>
        new([new Outgoing(message, tag)], null);

    /// <summary>This drone's scenario state, created on first use.</summary>
    private DroneScenarioState StateOf(string serialNumber)
    {
        if (!_drones.TryGetValue(serialNumber, out var state))
        {
            state = new DroneScenarioState();
            _drones.Add(serialNumber, state);
        }

        return state;
    }

    /// <summary>Per drone: a message held back for out-of-order delivery, and the end of a running signal-loss gap.</summary>
    private sealed class DroneScenarioState
    {
        public TelemetryMessage? Held { get; set; }

        public DateTimeOffset? SignalLostUntil { get; set; }
    }
}
