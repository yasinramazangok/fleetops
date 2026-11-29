// Extends a flight's REST track with live states while the flight is open.

import type { DroneState, TrackPoint } from '@/drones/types';

/** The track point a state stands for: its device time and measurements. */
export function trackPointFromState(state: DroneState): TrackPoint {
  return {
    recordedAt: state.lastTelemetryAt,
    latitude: state.latitude,
    longitude: state.longitude,
    altitudeM: state.altitudeM,
    speedMps: state.speedMps,
    batteryPct: state.batteryPct,
    status: state.operationalStatus,
  };
}

/**
 * Appends `point` only if it is newer than the track's last point; otherwise returns `track` itself,
 * so callers can tell "nothing changed" by identity. This drops repeats of the same telemetry
 * (e.g. a connectivity-only state change, or a point the REST track already contains).
 */
export function appendTrackPoint(track: readonly TrackPoint[], point: TrackPoint): readonly TrackPoint[] {
  const pointAt = Date.parse(point.recordedAt);
  if (Number.isNaN(pointAt)) return track;
  const last = track[track.length - 1];
  if (last !== undefined) {
    const lastAt = Date.parse(last.recordedAt);
    if (!Number.isNaN(lastAt) && pointAt <= lastAt) return track;
  }
  return [...track, point];
}
