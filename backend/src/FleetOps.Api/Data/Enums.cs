namespace FleetOps.Api.Data;

public enum UserRole
{
    Admin,
    Operator,
}

public enum OperationalStatus
{
    Idle,
    TakingOff,
    InFlight,
    Returning,
    Landing,
}

public enum ConnectivityStatus
{
    Online,
    Stale,
    Offline,
}

public enum FlightStatus
{
    InProgress,
    Completed,
}
