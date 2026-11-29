// Labels, tones and derived figures: status views, battery, counters, time ago, flight duration, track summary.
import { describe, expect, it } from '@jest/globals';

import { makeDrone, makePoint, makeState } from '@/testing/fixtures';

import {
  batteryIcon,
  batteryTone,
  connectivityStatusView,
  counterTone,
  fleetCounters,
  flightDurationMs,
  flightStatusView,
  formatTimeAgo,
  hasConnectivityIssue,
  isAirborne,
  operationalStatusView,
  roleLabel,
  summarizeTrack,
} from '../presentation';

const NOW = Date.parse('2026-11-28T12:00:00Z');
const secondsAgo = (s: number) => new Date(NOW - s * 1000).toISOString();

describe('status views', () => {
  it.each([
    ['Idle', 'İstasyonda', 'neutral'],
    ['TakingOff', 'Kalkıyor', 'info'],
    ['InFlight', 'Uçuşta', 'info'],
    ['Returning', 'Dönüyor', 'info'],
    ['Landing', 'İniyor', 'info'],
  ] as const)('operational %s → %s (%s)', (status, label, tone) => {
    expect(operationalStatusView(status)).toEqual({ label, tone });
  });

  it.each([
    ['Online', 'Bağlı', 'success'],
    ['Stale', 'Zayıf bağlantı', 'warning'],
    ['Offline', 'Bağlantı yok', 'danger'],
  ] as const)('connectivity %s → %s (%s)', (status, label, tone) => {
    expect(connectivityStatusView(status)).toEqual({ label, tone });
  });

  it.each([
    ['InProgress', 'Devam ediyor', 'info'],
    ['Completed', 'Tamamlandı', 'neutral'],
  ] as const)('flight %s → %s (%s)', (status, label, tone) => {
    expect(flightStatusView(status)).toEqual({ label, tone });
  });

  it('labels roles in Turkish', () => {
    expect(roleLabel('Admin')).toBe('Yönetici');
    expect(roleLabel('Operator')).toBe('Operatör');
  });
});

describe('batteryTone', () => {
  it.each([
    [0, 'danger'],
    [19.9, 'danger'],
    [20, 'success'],
    [100, 'success'],
  ] as const)('%s %% → %s', (pct, tone) => {
    expect(batteryTone(pct)).toBe(tone);
  });
});

describe('batteryIcon', () => {
  it.each([
    [0, 'battery-alert-variant-outline'],
    [19.9, 'battery-alert-variant-outline'],
    [20, 'battery-20'],
    [24, 'battery-20'],
    [25, 'battery-30'],
    [55, 'battery-60'],
    [94, 'battery-90'],
    [95, 'battery'],
    [100, 'battery'],
  ] as const)('%s %% → %s', (pct, icon) => {
    expect(batteryIcon(pct)).toBe(icon);
  });
});

describe('counterTone', () => {
  it('keeps every counter neutral at zero', () => {
    expect(counterTone('total', 0)).toBe('neutral');
    expect(counterTone('airborne', 0)).toBe('neutral');
    expect(counterTone('connectivityIssues', 0)).toBe('neutral');
  });

  it('colours only non-zero airborne (info) and connectivity issue (warning) counts', () => {
    expect(counterTone('total', 5)).toBe('neutral');
    expect(counterTone('airborne', 2)).toBe('info');
    expect(counterTone('connectivityIssues', 1)).toBe('warning');
  });
});

describe('isAirborne / hasConnectivityIssue', () => {
  it('treats a drone without state as neither airborne nor having a connectivity issue', () => {
    expect(isAirborne(null)).toBe(false);
    expect(hasConnectivityIssue(null)).toBe(false);
  });

  it('is airborne in every status except Idle', () => {
    expect(isAirborne(makeState({ operationalStatus: 'Idle' }))).toBe(false);
    expect(isAirborne(makeState({ operationalStatus: 'TakingOff' }))).toBe(true);
    expect(isAirborne(makeState({ operationalStatus: 'Landing' }))).toBe(true);
  });

  it('has a connectivity issue when Stale or Offline', () => {
    expect(hasConnectivityIssue(makeState({ connectivityStatus: 'Online' }))).toBe(false);
    expect(hasConnectivityIssue(makeState({ connectivityStatus: 'Stale' }))).toBe(true);
    expect(hasConnectivityIssue(makeState({ connectivityStatus: 'Offline' }))).toBe(true);
  });
});

describe('fleetCounters (Toplam, Havada, Bağlantı sorunu)', () => {
  it('is all zeros for an empty fleet', () => {
    expect(fleetCounters([])).toEqual({ total: 0, airborne: 0, connectivityIssues: 0 });
  });

  it('counts a mixed fleet; a drone without state counts only in the total', () => {
    const drones = [
      makeDrone('1', null),
      makeDrone('2', makeState({ operationalStatus: 'Idle', connectivityStatus: 'Online' })),
      makeDrone('3', makeState({ operationalStatus: 'InFlight', connectivityStatus: 'Online' })),
      makeDrone('4', makeState({ operationalStatus: 'Returning', connectivityStatus: 'Stale' })),
      makeDrone('5', makeState({ operationalStatus: 'Idle', connectivityStatus: 'Offline' })),
    ];

    expect(fleetCounters(drones)).toEqual({ total: 5, airborne: 2, connectivityIssues: 2 });
  });

  it('counts an airborne drone that has gone Offline as airborne (current behaviour: last known status is kept)', () => {
    const drones = [makeDrone('1', makeState({ operationalStatus: 'InFlight', connectivityStatus: 'Offline' }))];

    expect(fleetCounters(drones)).toEqual({ total: 1, airborne: 1, connectivityIssues: 1 });
  });
});

describe('formatTimeAgo', () => {
  it.each([
    [0, 'Az önce'],
    [4.9, 'Az önce'],
    [5, '5 sn önce'],
    [59, '59 sn önce'],
    [60, '1 dk önce'],
    [59 * 60 + 59, '59 dk önce'],
    [60 * 60, '1 sa önce'],
    [23 * 3600 + 3599, '23 sa önce'],
    [24 * 3600, '1 gün önce'],
  ])('%s s ago → %s', (seconds, expected) => {
    expect(formatTimeAgo(secondsAgo(seconds), NOW)).toBe(expected);
  });

  it('shows "Az önce" for a timestamp in the future (clock skew)', () => {
    expect(formatTimeAgo(secondsAgo(-30), NOW)).toBe('Az önce');
  });

  it('shows "Az önce" for an unparseable timestamp', () => {
    expect(formatTimeAgo('not a date', NOW)).toBe('Az önce');
  });
});

describe('flightDurationMs', () => {
  it('measures a closed flight from start to end', () => {
    expect(flightDurationMs('2026-11-28T11:00:00Z', '2026-11-28T11:12:30Z', NOW)).toBe(750_000);
  });

  it('measures an open flight up to now', () => {
    expect(flightDurationMs('2026-11-28T11:59:00Z', null, NOW)).toBe(60_000);
  });

  it('is null when start or end cannot be parsed', () => {
    expect(flightDurationMs('bad', null, NOW)).toBeNull();
    expect(flightDurationMs('2026-11-28T11:00:00Z', 'bad', NOW)).toBeNull();
  });
});

describe('summarizeTrack', () => {
  it('is null for an empty track', () => {
    expect(summarizeTrack([])).toBeNull();
  });

  it('derives count, first/last time, max altitude and rounded battery', () => {
    const points = [
      makePoint('2026-11-28T11:00:00Z', { altitudeM: 10, batteryPct: 95.4 }),
      makePoint('2026-11-28T11:00:02Z', { altitudeM: 120.5, batteryPct: 90 }),
      makePoint('2026-11-28T11:00:04Z', { altitudeM: 60, batteryPct: 84.6 }),
    ];

    expect(summarizeTrack(points)).toEqual({
      pointCount: 3,
      firstAt: '2026-11-28T11:00:00Z',
      lastAt: '2026-11-28T11:00:04Z',
      maxAltitudeM: 120.5,
      batteryStartPct: 95,
      batteryEndPct: 85,
    });
  });
});
