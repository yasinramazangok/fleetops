import { apiRequest } from '@/api/client';

import type { DroneDetail, DroneSummary, FlightSummary, TrackPoint } from './types';

export const RECENT_FLIGHTS_LIMIT = 20;

/** Drones visible to the signed-in user, with their current state. The backend filters by access. */
export function fetchDrones(): Promise<DroneSummary[]> {
  return apiRequest<DroneSummary[]>('/api/drones');
}

/** One drone with its current state. `404` when it does not exist or is not visible to the user. */
export function fetchDrone(id: string): Promise<DroneDetail> {
  return apiRequest<DroneDetail>(`/api/drones/${encodeURIComponent(id)}`);
}

/** The drone's most recent flights, newest first. */
export function fetchDroneFlights(id: string, limit = RECENT_FLIGHTS_LIMIT): Promise<FlightSummary[]> {
  return apiRequest<FlightSummary[]>(`/api/drones/${encodeURIComponent(id)}/flights?limit=${limit}`);
}

/** A flight's track points, ordered by `recordedAt`. `404` when the flight is not visible. */
export function fetchFlightTrack(id: string): Promise<TrackPoint[]> {
  return apiRequest<TrackPoint[]>(`/api/flights/${encodeURIComponent(id)}/track`);
}
