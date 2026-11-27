// Same names as the API's operational status values; sent as strings.
internal enum FlightPhase
{
    Idle,
    TakingOff,
    InFlight,
    Returning,
    Landing,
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
    private const double ArrivalDistanceM = 1;

    private const double DrainPctPerSecond = 0.1;
    private const double RechargePctPerSecond = 1.0;

    private const double MetresPerDegreeLatitude = 111_320;

    private readonly string _serialNumber;
    private readonly double _homeLatitude;
    private readonly double _homeLongitude;
    private readonly double _metresPerDegreeLongitude;

    private DateTimeOffset _lastTick;
    private double _idleDurationSeconds;
    private double _secondsInPhase;
    private double _eastM;
    private double _northM;
    private double _altitudeM;
    private double _headingDeg;
    private double _batteryPct = 100;
    private double _circleDistanceM;

    /// <param name="initialIdleDelay">Extra time added to the first Idle phase, so several drones can start out of step.</param>
    public DroneSimulation(
        string serialNumber,
        double homeLatitude,
        double homeLongitude,
        DateTimeOffset startedAt,
        TimeSpan initialIdleDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialIdleDelay, TimeSpan.Zero);

        _serialNumber = serialNumber;
        _homeLatitude = homeLatitude;
        _homeLongitude = homeLongitude;
        _metresPerDegreeLongitude = MetresPerDegreeLatitude * Math.Cos(homeLatitude * Math.PI / 180);
        _lastTick = startedAt;
        _idleDurationSeconds = IdleDurationSeconds + initialIdleDelay.TotalSeconds;
    }

    public FlightPhase Phase { get; private set; } = FlightPhase.Idle;

    public TelemetryMessage Next(DateTimeOffset now)
    {
        var elapsedSeconds = Math.Max(0, (now - _lastTick).TotalSeconds);
        _lastTick = now;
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
                    if (phaseEnds) Enter(FlightPhase.Returning);
                    break;

                case FlightPhase.Returning:
                    FlyTowardsHome(step);
                    if (DistanceToHomeM() <= ArrivalDistanceM)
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
    private double SecondsLeftInPhase() => Phase switch
    {
        FlightPhase.Idle => _idleDurationSeconds - _secondsInPhase,
        FlightPhase.TakingOff => TakeOffDurationSeconds - _secondsInPhase,
        FlightPhase.InFlight => InFlightDurationSeconds - _secondsInPhase,
        FlightPhase.Returning => DistanceToHomeM() / CruiseSpeedMps,
        FlightPhase.Landing => LandingDurationSeconds - _secondsInPhase,
        _ => throw new InvalidOperationException($"Unknown phase {Phase}."),
    };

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

    private void UpdateBattery(double seconds)
    {
        var change = Phase == FlightPhase.Idle ? RechargePctPerSecond * seconds : -DrainPctPerSecond * seconds;
        _batteryPct = Math.Clamp(_batteryPct + change, 0, 100);
    }

    private double CurrentSpeedMps() => Phase switch
    {
        FlightPhase.TakingOff or FlightPhase.Landing => VerticalSpeedMps,
        FlightPhase.InFlight or FlightPhase.Returning => CruiseSpeedMps,
        _ => 0,
    };

    private double DistanceToHomeM() => Math.Sqrt(_eastM * _eastM + _northM * _northM);

    // Maps any angle to [0, 360).
    private static double NormalizeHeading(double degrees) => ((degrees % 360) + 360) % 360;
}
