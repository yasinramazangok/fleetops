// The one mapping from backend values to Turkish labels and status tones.

import type { UserRole } from '@/auth/types';
import { strings } from '@/strings';
import type { StatusTone } from '@/theme';

import type {
  ConnectivityStatus,
  DroneState,
  DroneSummary,
  FlightStatus,
  OperationalStatus,
  TrackPoint,
} from './types';

export type StatusView = { label: string; tone: StatusTone };

const LOW_BATTERY_PCT = 20;
// Telemetry arrives about every 2 s; below this an age in seconds is just noise.
const JUST_NOW_BELOW_S = 5;

export function operationalStatusView(status: OperationalStatus): StatusView {
  return {
    label: strings.labels.operational[status],
    tone: status === 'Idle' ? 'neutral' : 'info',
  };
}

const connectivityTones: Record<ConnectivityStatus, StatusTone> = {
  Online: 'success',
  Stale: 'warning',
  Offline: 'danger',
};

export function connectivityStatusView(status: ConnectivityStatus): StatusView {
  return { label: strings.labels.connectivity[status], tone: connectivityTones[status] };
}

export function flightStatusView(status: FlightStatus): StatusView {
  return {
    label: strings.labels.flightStatus[status],
    tone: status === 'InProgress' ? 'info' : 'neutral',
  };
}

/** Length of a flight; an open flight is measured up to `now`. Null when the start is unreadable. */
export function flightDurationMs(startedAt: string, endedAt: string | null, now: number): number | null {
  const start = Date.parse(startedAt);
  const end = endedAt === null ? now : Date.parse(endedAt);
  return Number.isNaN(start) || Number.isNaN(end) ? null : end - start;
}

export type TrackSummary = {
  pointCount: number;
  firstAt: string;
  lastAt: string;
  maxAltitudeM: number;
  batteryStartPct: number;
  batteryEndPct: number;
};

/** Figures derived from a track ordered by `recordedAt`. Null for an empty track. */
export function summarizeTrack(points: readonly TrackPoint[]): TrackSummary | null {
  const first = points[0];
  const last = points[points.length - 1];
  if (first === undefined || last === undefined) return null;

  return {
    pointCount: points.length,
    firstAt: first.recordedAt,
    lastAt: last.recordedAt,
    maxAltitudeM: Math.max(...points.map((p) => p.altitudeM)),
    batteryStartPct: Math.round(first.batteryPct),
    batteryEndPct: Math.round(last.batteryPct),
  };
}

export function roleLabel(role: UserRole): string {
  return strings.labels.role[role];
}

export function isAirborne(state: DroneState | null): boolean {
  return state !== null && state.operationalStatus !== 'Idle';
}

export function hasConnectivityIssue(state: DroneState | null): boolean {
  return state !== null && state.connectivityStatus !== 'Online';
}

export type FleetCounters = { total: number; airborne: number; connectivityIssues: number };

/** The drone list's summary counters: Toplam, Havada, Bağlantı sorunu. */
export function fleetCounters(drones: readonly DroneSummary[]): FleetCounters {
  return {
    total: drones.length,
    airborne: drones.filter((d) => isAirborne(d.state)).length,
    connectivityIssues: drones.filter((d) => hasConnectivityIssue(d.state)).length,
  };
}

export function batteryTone(batteryPct: number): StatusTone {
  return batteryPct < LOW_BATTERY_PCT ? 'danger' : 'success';
}

export function formatTimeAgo(isoTimestamp: string, now: number): string {
  const then = Date.parse(isoTimestamp);
  // Device and server clocks can differ slightly; never show a negative age.
  const seconds = Number.isNaN(then) ? 0 : Math.max(0, Math.floor((now - then) / 1000));
  if (seconds < JUST_NOW_BELOW_S) return strings.timeAgo.justNow;
  if (seconds < 60) return strings.timeAgo.seconds(seconds);
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return strings.timeAgo.minutes(minutes);
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return strings.timeAgo.hours(hours);
  return strings.timeAgo.days(Math.floor(hours / 24));
}
