// Value formatting for display. Dates are formatted by hand instead of with Intl:
// Hermes' Intl locale/time-zone support on Android has varied between versions,
// while the local-time getters of Date reliably use the device's time zone.

import { strings } from '@/strings';

// Two-digit, zero-padded number for dates and times.
function pad2(n: number): string {
  return n < 10 ? `0${n}` : String(n);
}

/** UTC ISO timestamp → device-local `28.11.2026 14:05`. */
export function formatDateTime(isoTimestamp: string): string {
  const date = new Date(isoTimestamp);
  if (Number.isNaN(date.getTime())) return strings.flightDetail.unknown;
  const day = `${pad2(date.getDate())}.${pad2(date.getMonth() + 1)}.${date.getFullYear()}`;
  return `${day} ${pad2(date.getHours())}:${pad2(date.getMinutes())}`;
}

// Below this, seconds still matter and are shown.
const SHOW_SECONDS_BELOW_MIN = 10;

/** `45 sn`, `1 dk 43 sn`, `12 dk`, `1 sa 5 dk`. Negative durations (clock skew) count as zero. */
export function formatDuration(ms: number): string {
  const seconds = Math.max(0, Math.floor(ms / 1000));
  if (seconds < 60) return strings.duration.seconds(seconds);
  const minutes = Math.floor(seconds / 60);
  if (minutes < SHOW_SECONDS_BELOW_MIN) return strings.duration.minutesAndSeconds(minutes, seconds % 60);
  if (minutes < 60) return strings.duration.minutes(minutes);
  return strings.duration.hoursAndMinutes(Math.floor(minutes / 60), minutes % 60);
}

/** `270° · Batı`: whole degrees in 0–359 plus the nearest of eight compass points. */
export function formatHeading(headingDeg: number): string {
  const degrees = ((Math.round(headingDeg) % 360) + 360) % 360;
  const direction = strings.compass[Math.round(degrees / 45) % 8];
  return strings.units.heading(degrees, direction);
}

/** `36.81000, 34.64000`: standard decimal-degree notation. */
export function formatCoordinates(latitude: number, longitude: number): string {
  return `${latitude.toFixed(5)}, ${longitude.toFixed(5)}`;
}

/** Altitude in whole metres, e.g. `30 m`. */
export function formatAltitude(altitudeM: number): string {
  return strings.units.meters(Math.round(altitudeM));
}

/** Speed in whole metres per second, e.g. `10 m/s`. */
export function formatSpeed(speedMps: number): string {
  return strings.units.metersPerSecond(Math.round(speedMps));
}
