// Shapes of the API contract (docs/architecture/api-contract.md → Shapes).

export type OperationalStatus = 'Idle' | 'TakingOff' | 'InFlight' | 'Returning' | 'Landing';

export type ConnectivityStatus = 'Online' | 'Stale' | 'Offline';

export type DroneState = {
  droneId: string;
  version: number;
  operationalStatus: OperationalStatus;
  connectivityStatus: ConnectivityStatus;
  latitude: number;
  longitude: number;
  altitudeM: number;
  speedMps: number;
  headingDeg: number;
  batteryPct: number;
  lastTelemetryAt: string;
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
