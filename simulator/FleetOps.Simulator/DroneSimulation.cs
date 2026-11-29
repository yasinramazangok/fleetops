// Same names as the API's operational status values; sent as strings.
internal enum FlightPhase
{
    Idle,
    TakingOff,
    InFlight,
    Returning,
    Landing,
}

/// <summary>How fast a drone's battery drains in flight, relative to normal, and how far it can be charged.</summary>
internal sealed record BatteryProfile(double DrainMultiplier, double ChargeLimitPct)
{
    public static readonly BatteryProfile Normal = new(1, 100);

    // Drains fast and holds only part of a charge, so it reaches the low-battery threshold mid-flight.
    public static readonly BatteryProfile Worn = new(5, 55);
}

/// <summary>
/// Simulates one drone's flight cycle: Idle → TakingOff → InFlight → Returning → Landing → Idle, repeating.
/// Time-driven and free of I/O: the caller passes the current time and gets the telemetry for that moment.
/// </summary>
internal sealed class DroneSimulation
{
    private const double IdleDurationSeconds = 10;
    private const double TakeOffDurationSeconds = 8;
    private const double InFlightDurationSeconds = 60;
    private const double LandingDurationSeconds = 8;

    private const double CruiseAltitudeM = 30;
    private const double CruiseSpeedMps = 10;
    private const double VerticalSpeedMps = CruiseAltitudeM / TakeOffDurationSeconds;
    private const double CircleRadiusM = 150;

    private const double DrainPctPerSecond = 0.1;
    private const double RechargePctPerSecond = 1.0;

    /// <summary>An InFlight drone whose battery falls to this level turns back home early.</summary>
    public const double LowBatteryReturnPct = 25;

    private const double MetresPerDegreeLatitude = 111_320;

    private readonly string _serialNumber;
    private readonly double _homeLatitude;
    private readonly double _homeLongitude;
    private readonly double _metresPerDegreeLongitude;
    private readonly BatteryProfile _battery;

    private DateTimeOffset _lastTick;
    private double _idleDurationSeconds;
    private double _secondsInPhase;
    private double _eastM;
    private double _northM;
    private double _altitudeM;
    private double _headingDeg;
    private double _batteryPct;
    private double _circleDistanceM;

    /// <summary>A drone Idle at its home point with a full charge (up to the battery's limit), clock starting at <paramref name="startedAt"/>.</summary>
    /// <param name="initialIdleDelay">Extra time added to the first Idle phase, so several drones can start out of step.</param>
    public DroneSimulation(
        string serialNumber,
        double homeLatitude,
        double homeLongitude,
        DateTimeOffset startedAt,
        TimeSpan initialIdleDelay,
        BatteryProfile battery)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialIdleDelay, TimeSpan.Zero);

        _serialNumber = serialNumber;
        _homeLatitude = homeLatitude;
        _homeLongitude = homeLongitude;
        _metresPerDegreeLongitude = MetresPerDegreeLatitude * Math.Cos(homeLatitude * Math.PI / 180);
        _battery = battery;
        _batteryPct = battery.ChargeLimitPct;
        _lastTick = startedAt;
        _idleDurationSeconds = IdleDurationSeconds + initialIdleDelay.TotalSeconds;
    }

    public string SerialNumber => _serialNumber;

    public FlightPhase Phase { get; private set; } = FlightPhase.Idle;

    /// <summary>True if the last <see cref="Next"/> call turned the drone back home because of low battery.</summary>
    public bool StartedLowBatteryReturn { get; private set; }

    /// <summary>Advances the flight model to <paramref name="now"/> and returns the reading for that moment, with a new messageId.</summary>
    public TelemetryMessage Next(DateTimeOffset now)
    {
        var elapsedSeconds = Math.Max(0, (now - _lastTick).TotalSeconds);
        _lastTick = now;
        StartedLowBatteryReturn = false;
        Advance(elapsedSeconds);

        return new TelemetryMessage(
            MessageId: Guid.CreateVersion7(),
            SerialNumber: _serialNumber,
            RecordedAt: now,
            Latitude: _homeLatitude + _northM / MetresPerDegreeLatitude,
            Longitude: _homeLongitude + _eastM / _metresPerDegreeLongitude,
            AltitudeM: _altitudeM,
            SpeedMps: CurrentSpeedMps(),
            HeadingDeg: _headingDeg,
            BatteryPct: (int)Math.Floor(_batteryPct),
            Status: Phase.ToString());
    }

    // Consumes the elapsed time phase by phase, so a long gap still passes through every transition.
    private void Advance(double seconds)
    {
        var remaining = seconds;

        while (remaining > 0)
        {
            // Decided before the step: does InFlight end because the battery runs low, rather than on time?
            var lowBatteryFirst = Phase == FlightPhase.InFlight
                && SecondsUntilLowBattery() < InFlightDurationSeconds - _secondsInPhase;

            var timeLeft = SecondsLeftInPhase();
            var phaseEnds = remaining >= timeLeft;
            var step = phaseEnds ? timeLeft : remaining;

            UpdateBattery(step);
            _secondsInPhase += step;
            remaining -= step;

            switch (Phase)
            {
                case FlightPhase.Idle:
                    if (phaseEnds) Enter(FlightPhase.TakingOff);
                    break;

                case FlightPhase.TakingOff:
                    _altitudeM = phaseEnds ? CruiseAltitudeM : CruiseAltitudeM * _secondsInPhase / TakeOffDurationSeconds;
                    if (phaseEnds) Enter(FlightPhase.InFlight);
                    break;

                case FlightPhase.InFlight:
                    FlyCircle(step);
                    if (phaseEnds)
                    {
                        StartedLowBatteryReturn |= lowBatteryFirst;
                        Enter(FlightPhase.Returning);
                    }
                    break;

                case FlightPhase.Returning:
                    FlyTowardsHome(step);
                    if (phaseEnds) // arrival time, so the result does not depend on the step size
                    {
                        _eastM = 0;
                        _northM = 0;
                        Enter(FlightPhase.Landing);
                    }
                    break;

                case FlightPhase.Landing:
                    _altitudeM = phaseEnds ? 0 : CruiseAltitudeM * (1 - _secondsInPhase / LandingDurationSeconds);
                    if (phaseEnds) Enter(FlightPhase.Idle);
                    break;
            }
        }
    }

    // Returning has no fixed duration: it lasts until the drone is back home at cruise speed.
    // Idle lasts at least its duration and until the battery is charged; InFlight ends early on low battery.
    private double SecondsLeftInPhase() => Phase switch
    {
        FlightPhase.Idle => Math.Max(
            Math.Max(0, _idleDurationSeconds - _secondsInPhase),
            (_battery.ChargeLimitPct - _batteryPct) / RechargePctPerSecond),
        FlightPhase.TakingOff => TakeOffDurationSeconds - _secondsInPhase,
        FlightPhase.InFlight => Math.Min(InFlightDurationSeconds - _secondsInPhase, SecondsUntilLowBattery()),
        FlightPhase.Returning => DistanceToHomeM() / CruiseSpeedMps,
        FlightPhase.Landing => LandingDurationSeconds - _secondsInPhase,
        _ => throw new InvalidOperationException($"Unknown phase {Phase}."),
    };

    /// <summary>Flight time left until the battery reaches <see cref="LowBatteryReturnPct"/> at this drone's drain rate.</summary>
    private double SecondsUntilLowBattery() =>
        Math.Max(0, (_batteryPct - LowBatteryReturnPct) / (DrainPctPerSecond * _battery.DrainMultiplier));

    /// <summary>Switches to the next phase and resets the per-phase counters.</summary>
    private void Enter(FlightPhase phase)
    {
        Phase = phase;
        _secondsInPhase = 0;

        if (phase == FlightPhase.InFlight)
        {
            _circleDistanceM = 0;
        }
        else if (phase == FlightPhase.Idle)
        {
            _idleDurationSeconds = IdleDurationSeconds; // only the first Idle carries the initial delay
        }
    }

    // Circle through home with its centre CircleRadiusM east of home, flown clockwise starting northwards.
    private void FlyCircle(double seconds)
    {
        _circleDistanceM += CruiseSpeedMps * seconds;
        var angle = _circleDistanceM / CircleRadiusM;

        _eastM = CircleRadiusM - CircleRadiusM * Math.Cos(angle);
        _northM = CircleRadiusM * Math.Sin(angle);
        _headingDeg = NormalizeHeading(angle * 180 / Math.PI);
    }

    /// <summary>Straight line back to home at cruise speed, heading towards home; never overshoots.</summary>
    private void FlyTowardsHome(double seconds)
    {
        var distance = DistanceToHomeM();
        if (distance <= 0)
        {
            return;
        }

        _headingDeg = NormalizeHeading(Math.Atan2(-_eastM, -_northM) * 180 / Math.PI);

        var travelled = Math.Min(distance, CruiseSpeedMps * seconds);
        var fraction = 1 - travelled / distance;
        _eastM *= fraction;
        _northM *= fraction;
    }

    /// <summary>Charges while Idle, drains in every other phase (faster with a worn battery); clamped to 0..ChargeLimitPct.</summary>
    private void UpdateBattery(double seconds)
    {
        var change = Phase == FlightPhase.Idle
            ? RechargePctPerSecond * seconds
            : -DrainPctPerSecond * _battery.DrainMultiplier * seconds;
        _batteryPct = Math.Clamp(_batteryPct + change, 0, _battery.ChargeLimitPct);
    }

    /// <summary>Reported speed: vertical speed while climbing or descending, cruise speed in the air, 0 when Idle.</summary>
    private double CurrentSpeedMps() => Phase switch
    {
        FlightPhase.TakingOff or FlightPhase.Landing => VerticalSpeedMps,
        FlightPhase.InFlight or FlightPhase.Returning => CruiseSpeedMps,
        _ => 0,
    };

    /// <summary>Horizontal distance from the home point, in metres.</summary>
    private double DistanceToHomeM() => Math.Sqrt(_eastM * _eastM + _northM * _northM);

    // Maps any angle to [0, 360).
    private static double NormalizeHeading(double degrees) => ((degrees % 360) + 360) % 360;
}
