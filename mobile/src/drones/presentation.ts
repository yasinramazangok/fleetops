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

/** Label and tone of an operational status: Idle is neutral, every airborne phase is info. */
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

/** Label and tone of a connectivity status: Online success, Stale warning, Offline danger. */
export function connectivityStatusView(status: ConnectivityStatus): StatusView {
  return { label: strings.labels.connectivity[status], tone: connectivityTones[status] };
}

/** Label and tone of a flight status: in progress is info, completed neutral. */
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

/** Turkish label of a user role. */
export function roleLabel(role: UserRole): string {
  return strings.labels.role[role];
}

/** True for a drone with a state in any phase other than Idle. */
export function isAirborne(state: DroneState | null): boolean {
  return state !== null && state.operationalStatus !== 'Idle';
}

/** True for a drone that is Stale or Offline; a drone without state has no issue yet. */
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

/** Colour of a summary counter: only a non-zero airborne or connectivity count carries meaning. */
export function counterTone(counter: keyof FleetCounters, count: number): StatusTone {
  if (count === 0) return 'neutral';
  switch (counter) {
    case 'total':
      return 'neutral';
    case 'airborne':
      return 'info';
    case 'connectivityIssues':
      return 'warning';
  }
}

/** Danger below 20 %, otherwise success. */
export function batteryTone(batteryPct: number): StatusTone {
  return batteryPct < LOW_BATTERY_PCT ? 'danger' : 'success';
}

// Material Community Icons battery glyphs, 10 % steps up to full.
const BATTERY_LEVEL_ICONS = [
  'battery-10',
  'battery-20',
  'battery-30',
  'battery-40',
  'battery-50',
  'battery-60',
  'battery-70',
  'battery-80',
  'battery-90',
  'battery',
] as const;

export type BatteryIcon = 'battery-alert-variant-outline' | (typeof BATTERY_LEVEL_ICONS)[number];

/** The battery glyph for a level: an alert below the low-battery limit, otherwise the nearest 10 % step. */
export function batteryIcon(batteryPct: number): BatteryIcon {
  if (batteryTone(batteryPct) === 'danger') return 'battery-alert-variant-outline';
  const step = Math.min(BATTERY_LEVEL_ICONS.length, Math.max(1, Math.round(batteryPct / 10)));
  return BATTERY_LEVEL_ICONS[step - 1] ?? 'battery';
}

/** "Last seen" text: just now under 5 s, then seconds, minutes, hours or days ago. */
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
