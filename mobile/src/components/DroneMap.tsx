import { useEffect, useRef } from 'react';
import { StyleSheet, View } from 'react-native';
import MapView, { Marker, Polyline } from 'react-native-maps';

import { regionFor, type Coordinate } from '@/drones/region';
import { colors, radius } from '@/theme';

export type MapMarker = Coordinate & { key: string; title: string; color: string };

type Props = {
  markers: readonly MapMarker[];
  /** Drawn as a line, e.g. a flight track. */
  path?: readonly Coordinate[];
};

const MAP_HEIGHT = 240;

/** A map fitted to its markers and path. Needs at least one marker or path point. */
export function DroneMap({ markers, path = [] }: Props) {
  const mapRef = useRef<MapView>(null);
  const region = regionFor([...markers, ...path]);
  const { latitude, longitude, latitudeDelta, longitudeDelta } = region;
  const isFirstRegion = useRef(true);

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
      <MapView ref={mapRef} style={styles.map} initialRegion={region} toolbarEnabled={false}>
        {path.length > 1 ? (
          <Polyline
            coordinates={path.map(({ latitude, longitude }) => ({ latitude, longitude }))}
            strokeColor={colors.accent}
            strokeWidth={4}
          />
        ) : null}
        {markers.map((marker) => (
          <Marker
            key={marker.key}
            coordinate={{ latitude: marker.latitude, longitude: marker.longitude }}
            title={marker.title}
            pinColor={marker.color}
          />
        ))}
      </MapView>
    </View>
  );
}

const styles = StyleSheet.create({
  clip: {
    height: MAP_HEIGHT,
    borderRadius: radius.md,
    overflow: 'hidden',
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border,
    backgroundColor: colors.track,
  },
  map: {
    flex: 1,
  },
});
