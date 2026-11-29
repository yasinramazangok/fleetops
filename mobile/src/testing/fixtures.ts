// Builders for unit tests. Not imported by app code.

import type { DroneState, DroneSummary, TrackPoint } from '@/drones/types';

/** An Idle, Online drone state at version 1 with a full battery; override what a test needs. */
export function makeState(overrides: Partial<DroneState> = {}): DroneState {
  return {
    droneId: 'drone-1',
    version: 1,
    operationalStatus: 'Idle',
    connectivityStatus: 'Online',
    latitude: 36.81,
    longitude: 34.64,
    altitudeM: 0,
    speedMps: 0,
    headingDeg: 0,
    batteryPct: 100,
    lastTelemetryAt: '2026-11-28T12:00:00Z',
    lastReceivedAt: '2026-11-28T12:00:00.200Z',
    currentFlightId: null,
    ...overrides,
  };
}

/** A drone list item with the given id and state (null: no telemetry yet). */
export function makeDrone(id: string, state: DroneState | null): DroneSummary {
  return {
    id,
    name: `Drone ${id}`,
    serialNumber: `FO-UAV-${id}`,
    model: 'Test',
    homeLatitude: 36.81,
    homeLongitude: 34.64,
    state,
  };
}

/** An InFlight track point at the given device time; override what a test needs. */
export function makePoint(recordedAt: string, overrides: Partial<TrackPoint> = {}): TrackPoint {
  return {
    recordedAt,
    latitude: 36.81,
    longitude: 34.64,
    altitudeM: 50,
    speedMps: 10,
    batteryPct: 80,
    status: 'InFlight',
    ...overrides,
  };
}
