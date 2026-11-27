// The one mapping from backend values to Turkish labels and status tones.

import type { UserRole } from '@/auth/types';
import { strings } from '@/strings';
import type { StatusTone } from '@/theme';

import type { ConnectivityStatus, DroneState, OperationalStatus } from './types';

export type StatusView = { label: string; tone: StatusTone };

const LOW_BATTERY_PCT = 20;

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

export function roleLabel(role: UserRole): string {
  return strings.labels.role[role];
}

export function isAirborne(state: DroneState | null): boolean {
  return state !== null && state.operationalStatus !== 'Idle';
}

export function hasConnectivityIssue(state: DroneState | null): boolean {
  return state !== null && state.connectivityStatus !== 'Online';
}

export function batteryTone(batteryPct: number): StatusTone {
  return batteryPct < LOW_BATTERY_PCT ? 'danger' : 'success';
}

export function formatTimeAgo(isoTimestamp: string, now: number): string {
  const then = Date.parse(isoTimestamp);
  // Device and server clocks can differ slightly; never show a negative age.
  const seconds = Number.isNaN(then) ? 0 : Math.max(0, Math.floor((now - then) / 1000));
  if (seconds < 60) return strings.timeAgo.seconds(seconds);
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return strings.timeAgo.minutes(minutes);
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return strings.timeAgo.hours(hours);
  return strings.timeAgo.days(Math.floor(hours / 24));
}
