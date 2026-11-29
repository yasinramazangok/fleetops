// Display formatting of dates, durations, headings, coordinates, altitude and speed.
import { describe, expect, it } from '@jest/globals';

import {
  formatAltitude,
  formatCoordinates,
  formatDateTime,
  formatDuration,
  formatHeading,
  formatSpeed,
} from '../format';

// formatDateTime shows device-local time; build inputs from local dates so the tests pass in any time zone.
const localIso = (y: number, mo: number, d: number, h: number, mi: number) =>
  new Date(y, mo - 1, d, h, mi).toISOString();

describe('formatDateTime', () => {
  it('formats as local dd.MM.yyyy HH:mm', () => {
    expect(formatDateTime(localIso(2026, 11, 28, 14, 5))).toBe('28.11.2026 14:05');
  });

  it('zero-pads day, month, hours and minutes', () => {
    expect(formatDateTime(localIso(2026, 2, 1, 3, 4))).toBe('01.02.2026 03:04');
  });

  it('shows a dash for an unparseable timestamp', () => {
    expect(formatDateTime('not a date')).toBe('—');
  });
});

describe('formatDuration', () => {
  it.each([
    [45_000, '45 sn'],
    [0, '0 sn'],
    [-5_000, '0 sn'],
    [103_000, '1 dk 43 sn'],
    [120_000, '2 dk'],
    [599_000, '9 dk 59 sn'],
    [12 * 60_000 + 30_000, '12 dk'],
    [65 * 60_000, '1 sa 5 dk'],
    [60 * 60_000, '1 sa'],
  ])('%s ms → %s', (ms, expected) => {
    expect(formatDuration(ms)).toBe(expected);
  });
});

describe('formatHeading', () => {
  it.each([
    [0, '0° · Kuzey'],
    [90, '90° · Doğu'],
    [270, '270° · Batı'],
    [359.6, '0° · Kuzey'],
    [-90, '270° · Batı'],
    [22, '22° · Kuzey'],
    [23, '23° · Kuzeydoğu'],
    [337, '337° · Kuzeybatı'],
    [338, '338° · Kuzey'],
  ])('%s → %s', (deg, expected) => {
    expect(formatHeading(deg)).toBe(expected);
  });
});

describe('number formats', () => {
  it('shows coordinates with five decimals', () => {
    expect(formatCoordinates(36.81, 34.640004)).toBe('36.81000, 34.64000');
  });

  it('rounds altitude and speed', () => {
    expect(formatAltitude(119.6)).toBe('120 m');
    expect(formatSpeed(14.4)).toBe('14 m/s');
  });
});
