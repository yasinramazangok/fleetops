// Map geometry: distances, merging markers in the same place, and fitting the map region.
import { describe, expect, it } from '@jest/globals';

import { combineIfSamePlace, distanceMeters, regionFor } from '../region';

const HOME = { latitude: 36.81, longitude: 34.64 };
// One meter of latitude in degrees (Earth radius 6 371 km).
const METER_DEG = 180 / (Math.PI * 6_371_000);
const north = (meters: number) => ({ latitude: HOME.latitude + meters * METER_DEG, longitude: HOME.longitude });

describe('distanceMeters', () => {
  it('is zero for the same point', () => {
    expect(distanceMeters(HOME, HOME)).toBe(0);
  });

  it('is about 111.2 km for one degree of latitude', () => {
    expect(distanceMeters({ latitude: 0, longitude: 0 }, { latitude: 1, longitude: 0 })).toBeCloseTo(111_195, 0);
  });

  it('is symmetric', () => {
    const other = { latitude: 36.9, longitude: 34.7 };

    expect(distanceMeters(HOME, other)).toBeCloseTo(distanceMeters(other, HOME), 6);
  });
});

describe('combineIfSamePlace (5 m merged-marker rule)', () => {
  const home = { ...HOME, title: 'Ev noktası', key: 'home' };

  it('merges two markers within 5 m into one at the second place, titled "first · second"', () => {
    const current = { ...north(3), title: 'Mevcut konum', key: 'current' };

    expect(combineIfSamePlace(home, current)).toEqual([{ ...current, title: 'Ev noktası · Mevcut konum' }]);
  });

  it('merges markers just under 5 m apart', () => {
    const current = { ...north(4.99), title: 'Mevcut konum', key: 'current' };

    expect(combineIfSamePlace(home, current)).toHaveLength(1);
  });

  it('keeps both markers when they are more than 5 m apart', () => {
    const current = { ...north(10), title: 'Mevcut konum', key: 'current' };

    expect(combineIfSamePlace(home, current)).toEqual([home, current]);
  });
});

describe('regionFor', () => {
  it('centres a single point with the minimum delta', () => {
    expect(regionFor([HOME])).toEqual({ ...HOME, latitudeDelta: 0.01, longitudeDelta: 0.01 });
  });

  it('centres on the midpoint and adds a 1.4× margin to the span', () => {
    const region = regionFor([
      { latitude: 36.8, longitude: 34.6 },
      { latitude: 36.9, longitude: 34.8 },
    ]);

    expect(region.latitude).toBeCloseTo(36.85, 10);
    expect(region.longitude).toBeCloseTo(34.7, 10);
    expect(region.latitudeDelta).toBeCloseTo(0.14, 10);
    expect(region.longitudeDelta).toBeCloseTo(0.28, 10);
  });

  it('clamps a small span to the minimum delta per axis', () => {
    const region = regionFor([
      { latitude: 36.8, longitude: 34.6 },
      { latitude: 36.801, longitude: 34.7 },
    ]);

    expect(region.latitudeDelta).toBe(0.01);
    expect(region.longitudeDelta).toBeCloseTo(0.14, 10);
  });
});
