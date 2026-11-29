/// <summary>
/// Scenario decisions: determinism per seed, duplicate and out-of-order delivery, and the signal-loss schedule
/// (first at 60 s, every 3 min, one drone for 20 s, rotating through joined drones); off sends everything unchanged.
/// </summary>
public sealed class ScenarioDirectorTests
{
    private const int Ticks = 2000;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] Serials = ["FO-UAV-0001", "FO-UAV-0002", "FO-UAV-0003", "FO-UAV-0004", "FO-UAV-0005"];

    [Fact]
    public void The_same_seed_gives_the_same_decisions_in_the_same_order()
    {
        Assert.Equal(Describe(Run(seed: 42)), Describe(Run(seed: 42)));
    }

    [Fact]
    public void A_different_seed_gives_different_decisions()
    {
        Assert.NotEqual(Describe(Run(seed: 42)), Describe(Run(seed: 43)));
    }

    [Fact]
    public void Every_scenario_happens_while_most_ticks_stay_normal()
    {
        var entries = Run(seed: 42);
        var tags = entries.SelectMany(e => e.Plan.Sends).Select(s => s.Tag).ToList();
        var events = entries.Select(e => e.Plan.Event).ToList();

        Assert.Contains("[duplicate]", tags);
        Assert.Contains("[late]", tags);
        Assert.Contains("[signal back]", tags);
        Assert.Contains("[held back]", events);
        Assert.Contains("[signal lost 20 s]", events);

        var normal = entries.Count(e => e.Plan.Event is null && e.Plan.Sends is [{ Tag: null }]);
        Assert.True(normal > entries.Count * 0.9, $"only {normal} of {entries.Count} ticks were normal");
    }

    [Fact]
    public void A_duplicate_resends_the_same_message_right_after_it()
    {
        foreach (var entry in Run(seed: 42).Where(e => e.Plan.Sends.Any(s => s.Tag == "[duplicate]")))
        {
            Assert.Equal(2, entry.Plan.Sends.Count);
            Assert.Same(entry.Current, entry.Plan.Sends[0].Message);
            Assert.Equal(entry.Current.MessageId, entry.Plan.Sends[1].Message.MessageId);
        }
    }

    [Fact]
    public void A_held_message_is_sent_late_right_after_the_next_one()
    {
        var entries = Run(seed: 42);

        foreach (var serial in Serials)
        {
            var forDrone = entries.Where(e => e.Current.SerialNumber == serial).ToList();
            for (var i = 0; i < forDrone.Count; i++)
            {
                if (forDrone[i].Plan.Event != "[held back]")
                {
                    continue;
                }

                Assert.Empty(forDrone[i].Plan.Sends);
                if (i + 1 == forDrone.Count)
                {
                    continue; // held back on the last tick of the run
                }

                var next = forDrone[i + 1];
                if (next.Plan.Event == "[signal lost 20 s]")
                {
                    continue; // the held message is lost with the signal
                }

                Assert.Equal(2, next.Plan.Sends.Count);
                Assert.Same(next.Current, next.Plan.Sends[0].Message);
                Assert.Equal("[late]", next.Plan.Sends[1].Tag);
                Assert.Same(forDrone[i].Current, next.Plan.Sends[1].Message);
                Assert.True(next.Plan.Sends[1].Message.RecordedAt < next.Plan.Sends[0].Message.RecordedAt);
            }
        }
    }

    [Fact]
    public void Signal_loss_silences_one_drone_for_20_seconds_at_a_time()
    {
        var entries = Run(seed: 42);
        var lostSince = new Dictionary<string, DateTimeOffset>();

        foreach (var entry in entries)
        {
            var serial = entry.Current.SerialNumber;

            if (entry.Plan.Event == "[signal lost 20 s]")
            {
                Assert.Empty(lostSince); // never two drones without signal at once
                Assert.Empty(entry.Plan.Sends);
                lostSince[serial] = entry.Now;
            }
            else if (lostSince.TryGetValue(serial, out var since))
            {
                var silent = entry.Now - since;
                if (silent < TimeSpan.FromSeconds(20))
                {
                    Assert.Empty(entry.Plan.Sends);
                    Assert.Null(entry.Plan.Event);
                }
                else
                {
                    Assert.True(silent < TimeSpan.FromSeconds(20) + Interval, $"silent for {silent}");
                    var send = Assert.Single(entry.Plan.Sends);
                    Assert.Equal("[signal back]", send.Tag);
                    Assert.Same(entry.Current, send.Message);
                    lostSince.Remove(serial);
                }
            }
            else
            {
                Assert.DoesNotContain(entry.Plan.Sends, s => s.Tag == "[signal back]");
            }
        }
    }

    [Fact]
    public void The_first_signal_loss_starts_60_seconds_after_start_on_the_first_drone()
    {
        var first = SignalLosses(Run(seed: 42))[0];

        Assert.Equal(Start.AddSeconds(60), first.Now);
        Assert.Equal("FO-UAV-0001", first.Serial);
    }

    [Fact]
    public void Signal_loss_rotates_through_the_fleet_every_3_minutes()
    {
        var losses = SignalLosses(Run(seed: 42));

        Assert.Equal(22, losses.Count); // 60 s + 21 × 180 s fit in the 4000 s run
        for (var k = 0; k < losses.Count; k++)
        {
            Assert.Equal(Start.AddSeconds(60 + 180 * k), losses[k].Now);
            Assert.Equal(Serials[k % Serials.Length], losses[k].Serial);
        }
    }

    [Fact]
    public void A_drone_that_has_not_joined_yet_is_skipped_in_the_rotation()
    {
        // UAV-02 joins only after the second gap is due; UAV-05 joins at start here.
        var fleet = Serials
            .Select(serial => (serial, serial == "FO-UAV-0002" ? Start.AddSeconds(300) : Start))
            .ToArray();

        var serials = SignalLosses(Run(seed: 42, fleet: fleet)).Take(6).Select(l => l.Serial);

        Assert.Equal(
            ["FO-UAV-0001", "FO-UAV-0003", "FO-UAV-0004", "FO-UAV-0005", "FO-UAV-0001", "FO-UAV-0002"],
            serials);
    }

    [Fact]
    public void Disabled_scenarios_send_every_message_once_unchanged()
    {
        foreach (var entry in Run(seed: 42, enabled: false))
        {
            Assert.Null(entry.Plan.Event);
            var send = Assert.Single(entry.Plan.Sends);
            Assert.Same(entry.Current, send.Message);
            Assert.Null(send.Tag);
        }
    }

    private sealed record Entry(DateTimeOffset Now, TelemetryMessage Current, TickPlan Plan);

    // Like Program: every tick, in fleet order, only drones that have joined. By default UAV-05 joins at 120 s.
    private static List<Entry> Run(
        int seed,
        bool enabled = true,
        (string Serial, DateTimeOffset JoinsAt)[]? fleet = null)
    {
        fleet ??= Serials
            .Select(serial => (serial, serial == "FO-UAV-0005" ? Start.AddSeconds(120) : Start))
            .ToArray();
        var director = new ScenarioDirector(seed, enabled, Start, fleet);
        var entries = new List<Entry>();

        for (var tick = 0; tick < Ticks; tick++)
        {
            var now = Start + tick * Interval;
            foreach (var (serial, joinsAt) in fleet)
            {
                if (now < joinsAt)
                {
                    continue;
                }

                var message = new TelemetryMessage(
                    Guid.NewGuid(), serial, now, 36.9, 34.9, 30, 10, 90, 80, nameof(FlightPhase.InFlight));
                entries.Add(new Entry(now, message, director.Plan(message, now)));
            }
        }

        return entries;
    }

    private static List<(DateTimeOffset Now, string Serial)> SignalLosses(List<Entry> entries) =>
        entries
            .Where(e => e.Plan.Event == "[signal lost 20 s]")
            .Select(e => (e.Now, e.Current.SerialNumber))
            .ToList();

    // Message ids differ between runs, so describe each send by its drone and time.
    private static List<string> Describe(List<Entry> entries) =>
        entries
            .Select(e => $"{e.Current.SerialNumber} {e.Now:O} {e.Plan.Event} "
                + string.Join(",", e.Plan.Sends.Select(s => $"{s.Message.RecordedAt:O}{s.Tag}")))
            .ToList();
}
