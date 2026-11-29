// Shapes of the API contract (docs/architecture/api-contract.md → Shapes).

export type OperationalStatus = 'Idle' | 'TakingOff' | 'InFlight' | 'Returning' | 'Landing';

export type ConnectivityStatus = 'Online' | 'Stale' | 'Offline';

export type DroneState = {
  droneId: string;
  /** Increases with every state change; a state is applied only if its version is higher (applyState). */
  version: number;
  operationalStatus: OperationalStatus;
  connectivityStatus: ConnectivityStatus;
  latitude: number;
  longitude: number;
  altitudeM: number;
  speedMps: number;
  headingDeg: number;
  batteryPct: number;
  /** UTC ISO timestamp: device time of the latest applied telemetry. */
  lastTelemetryAt: string;
  /** UTC ISO timestamp: when the server received it; "last seen" and staleness use this one. */
  lastReceivedAt: string;
  currentFlightId: string | null;
};

export type DroneSummary = {
  id: string;
  name: string;
  serialNumber: string;
  model: string;
  homeLatitude: number;
  homeLongitude: number;
  /** Null until the drone's first telemetry. */
  state: DroneState | null;
};

/** `GET /api/drones/{id}` returns the same shape as a list item. */
export type DroneDetail = DroneSummary;

export type FlightStatus = 'InProgress' | 'Completed';

export type FlightSummary = {
  id: string;
  droneId: string;
  startedAt: string;
  endedAt: string | null;
  status: FlightStatus;
};

export type TrackPoint = {
  recordedAt: string;
  latitude: number;
  longitude: number;
  altitudeM: number;
  speedMps: number;
  batteryPct: number;
  status: OperationalStatus;
};
