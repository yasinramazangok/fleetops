// Extending an open flight's track with live states: only newer points are appended.
import { describe, expect, it } from '@jest/globals';

import { makePoint, makeState } from '@/testing/fixtures';

import { appendTrackPoint, trackPointFromState } from '../liveTrack';

describe('trackPointFromState', () => {
  it('uses the device time and the measurements of the state', () => {
    const state = makeState({
      lastTelemetryAt: '2026-11-28T12:00:02Z',
      lastReceivedAt: '2026-11-28T12:00:03Z',
      latitude: 36.9,
      longitude: 34.7,
      altitudeM: 120,
      speedMps: 14,
      batteryPct: 64,
      operationalStatus: 'Returning',
    });

    expect(trackPointFromState(state)).toEqual({
      recordedAt: '2026-11-28T12:00:02Z',
      latitude: 36.9,
      longitude: 34.7,
      altitudeM: 120,
      speedMps: 14,
      batteryPct: 64,
      status: 'Returning',
    });
  });
});

describe('appendTrackPoint', () => {
  const track = [makePoint('2026-11-28T12:00:00Z'), makePoint('2026-11-28T12:00:02Z')];

  it('appends to an empty track', () => {
    const point = makePoint('2026-11-28T12:00:00Z');

    expect(appendTrackPoint([], point)).toEqual([point]);
  });

  it('appends a newer point as a new array without mutating the input', () => {
    const point = makePoint('2026-11-28T12:00:04Z');

    const next = appendTrackPoint(track, point);

    expect(next).toEqual([...track, point]);
    expect(next).not.toBe(track);
    expect(track).toHaveLength(2);
  });

  it('ignores a point with the same time as the last one (duplicate)', () => {
    expect(appendTrackPoint(track, makePoint('2026-11-28T12:00:02Z'))).toBe(track);
  });

  it('ignores a point older than the last one', () => {
    expect(appendTrackPoint(track, makePoint('2026-11-28T12:00:01Z'))).toBe(track);
  });

  it('compares instants, not strings', () => {
    // Same instant as the last point, written with an offset.
    expect(appendTrackPoint(track, makePoint('2026-11-28T15:00:02+03:00'))).toBe(track);
  });

  it('ignores a point whose time cannot be parsed', () => {
    expect(appendTrackPoint(track, makePoint('not a date'))).toBe(track);
  });

  it('appends when the last point time cannot be parsed', () => {
    const broken = [makePoint('not a date')];
    const point = makePoint('2026-11-28T12:00:00Z');

    expect(appendTrackPoint(broken, point)).toEqual([...broken, point]);
  });
});
