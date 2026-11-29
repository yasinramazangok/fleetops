import { useEffect, useRef, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import MapView, { Marker, Polyline } from 'react-native-maps';

import { regionFor, type Coordinate } from '@/drones/region';
import { colors, radius, size } from '@/theme';

import { Icon, useIconFontLoaded, type IconName } from './Icon';

export type MapMarker = Coordinate & { key: string; title: string; color: string; icon: IconName };

type Props = {
  markers: readonly MapMarker[];
  /** Drawn as a line, e.g. a flight track. */
  path?: readonly Coordinate[];
};

/** A map fitted to its markers and path. Needs at least one marker or path point. */
export function DroneMap({ markers, path = [] }: Props) {
  const mapRef = useRef<MapView>(null);
  const region = regionFor([...markers, ...path]);
  const { latitude, longitude, latitudeDelta, longitudeDelta } = region;
  const isFirstRegion = useRef(true);
  const iconFontLoaded = useIconFontLoaded();

  // initialRegion only applies on mount; refit when a refresh brings new coordinates.
  // Depends on the numbers, not on object identity, so re-renders do not move the map.
  useEffect(() => {
    if (isFirstRegion.current) {
      isFirstRegion.current = false;
      return;
    }
    mapRef.current?.animateToRegion({ latitude, longitude, latitudeDelta, longitudeDelta }, 300);
  }, [latitude, longitude, latitudeDelta, longitudeDelta]);

  return (
    <View style={styles.clip}>
      {/* The app is light-only; without this the map follows the system dark theme (both platforms). */}
      <MapView
        ref={mapRef}
        style={styles.map}
        initialRegion={region}
        toolbarEnabled={false}
        userInterfaceStyle="light"
      >
        {path.length > 1 ? (
          <Polyline
            coordinates={path.map(({ latitude, longitude }) => ({ latitude, longitude }))}
            strokeColor={colors.accent}
            strokeWidth={size.mapStroke}
          />
        ) : null}
        {markers.map((marker) => (
          // Icon and colour are part of the key: a marker that changes its look (an open flight's end
          // turning into the finished flag) is mounted afresh, so it is captured again.
          <MapPin
            key={`${marker.key}:${marker.icon}:${marker.color}`}
            marker={marker}
            iconFontLoaded={iconFontLoaded}
          />
        ))}
      </MapView>
    </View>
  );
}

// ---- Markers: everything about how a marker is drawn lives below. ----

/**
 * true: drawn markers, an icon in a circle of the exact token colour.
 * false: native pins via pinColor. Android tints those by hue only, so a grey (neutral) pin
 * would come out red; FALLBACK_PIN_COLORS maps such colours to a hue that means no problem.
 */
const DRAWN_MARKERS = true;

const FALLBACK_PIN_COLORS: Partial<Record<string, string>> = {
  [colors.status.neutral.solid]: colors.pinFallbackNeutral,
};

// One marker, drawn or as a native pin depending on DRAWN_MARKERS.
function MapPin({ marker, iconFontLoaded }: { marker: MapMarker; iconFontLoaded: boolean }) {
  if (!DRAWN_MARKERS) {
    return (
      <Marker
        coordinate={{ latitude: marker.latitude, longitude: marker.longitude }}
        title={marker.title}
        pinColor={FALLBACK_PIN_COLORS[marker.color] ?? marker.color}
      />
    );
  }

  return <DrawnPin marker={marker} iconFontLoaded={iconFontLoaded} />;
}

// How long a drawn marker keeps redrawing once its font is loaded and its view has laid out.
// Android captures the marker view as a bitmap; stopping on the first frame can capture the circle
// before the icon glyph is drawn.
const MARKER_SETTLE_MS = 500;

/**
 * Every marker tracks its own view from mount, whatever the font state was at that moment
 * (the font is usually loaded long before a map opens), and stops only after it has settled.
 */
function DrawnPin({ marker, iconFontLoaded }: { marker: MapMarker; iconFontLoaded: boolean }) {
  const [laidOut, setLaidOut] = useState(false);
  const [settled, setSettled] = useState(false);

  useEffect(() => {
    if (!iconFontLoaded || !laidOut) return;
    const timer = setTimeout(() => setSettled(true), MARKER_SETTLE_MS);
    return () => clearTimeout(timer);
  }, [iconFontLoaded, laidOut]);

  return (
    <Marker
      coordinate={{ latitude: marker.latitude, longitude: marker.longitude }}
      title={marker.title}
      anchor={{ x: 0.5, y: 0.5 }}
      tracksViewChanges={!settled}
    >
      <View style={[styles.marker, { backgroundColor: marker.color }]} onLayout={() => setLaidOut(true)}>
        <Icon name={marker.icon} size="sm" color={colors.onAccent} />
      </View>
    </Marker>
  );
}

const styles = StyleSheet.create({
  clip: {
    height: size.map,
    borderRadius: radius.md,
    overflow: 'hidden',
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border,
    backgroundColor: colors.track,
  },
  map: {
    flex: 1,
  },
  marker: {
    width: size.mapMarker,
    height: size.mapMarker,
    borderRadius: radius.full,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: size.mapMarkerBorder,
    borderColor: colors.surface,
  },
});
