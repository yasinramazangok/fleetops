import { strings } from '@/strings';

export type Coordinate = { latitude: number; longitude: number };

// Two pins closer than this sit on top of each other on the map.
const SAME_PLACE_METERS = 5;
const EARTH_RADIUS_METERS = 6_371_000;

/** Great-circle (haversine) distance in meters. */
export function distanceMeters(a: Coordinate, b: Coordinate): number {
  const toRad = (deg: number) => (deg * Math.PI) / 180;
  const dLat = toRad(b.latitude - a.latitude);
  const dLng = toRad(b.longitude - a.longitude);
  const h =
    Math.sin(dLat / 2) ** 2 + Math.cos(toRad(a.latitude)) * Math.cos(toRad(b.latitude)) * Math.sin(dLng / 2) ** 2;
  return 2 * EARTH_RADIUS_METERS * Math.asin(Math.min(1, Math.sqrt(h)));
}

/**
 * Both markers, or, when they are within a few meters, one marker at `second`'s place
 * (keeping its key and color) titled "first · second".
 */
export function combineIfSamePlace<T extends Coordinate & { title: string }>(first: T, second: T): T[] {
  if (distanceMeters(first, second) > SAME_PLACE_METERS) return [first, second];
  return [{ ...second, title: strings.map.combinedTitle(first.title, second.title) }];
}

export type Region = Coordinate & { latitudeDelta: number; longitudeDelta: number };

// About 1 km: keeps a single point or two nearby points from zooming in to street level.
const MIN_DELTA_DEG = 0.01;
const MARGIN_FACTOR = 1.4;

/** The smallest map region showing every coordinate, with a margin. Expects at least one coordinate. */
export function regionFor(coordinates: readonly Coordinate[]): Region {
  const lats = coordinates.map((c) => c.latitude);
  const lngs = coordinates.map((c) => c.longitude);
  const minLat = Math.min(...lats);
  const maxLat = Math.max(...lats);
  const minLng = Math.min(...lngs);
  const maxLng = Math.max(...lngs);

  return {
    latitude: (minLat + maxLat) / 2,
    longitude: (minLng + maxLng) / 2,
    latitudeDelta: Math.max(MIN_DELTA_DEG, (maxLat - minLat) * MARGIN_FACTOR),
    longitudeDelta: Math.max(MIN_DELTA_DEG, (maxLng - minLng) * MARGIN_FACTOR),
  };
}
