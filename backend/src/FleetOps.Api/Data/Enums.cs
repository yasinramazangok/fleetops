namespace FleetOps.Api.Data;

/// <summary>Admin sees every drone; Operator only assigned drones (ADR-008).</summary>
public enum UserRole
{
    Admin,
    Operator,
}

/// <summary>What the drone reports it is doing; on the current state, any value other than Idle means a flight is open.</summary>
public enum OperationalStatus
{
    Idle,
    TakingOff,
    InFlight,
    Returning,
    Landing,
}

/// <summary>Derived by the server from the time since the last received message (data-model.md, Connectivity).</summary>
public enum ConnectivityStatus
{
    Online,
    Stale,
    Offline,
}

/// <summary>A flight is InProgress until the next in-order Idle message closes it.</summary>
public enum FlightStatus
{
    InProgress,
    Completed,
}
