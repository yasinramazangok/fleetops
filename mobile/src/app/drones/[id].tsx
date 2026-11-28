import { useLocalSearchParams, useRouter } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { describeLoadError, isNotFound } from '@/api/loadError';
import { Badge } from '@/components/Badge';
import { BatteryBar } from '@/components/BatteryBar';
import { DroneMap, type MapMarker } from '@/components/DroneMap';
import { FlightRow } from '@/components/FlightRow';
import { InfoGrid } from '@/components/InfoGrid';
import { ScreenHeader } from '@/components/ScreenHeader';
import { ErrorState, InlineError, LoadingState, NotFoundState } from '@/components/ScreenStates';
import { Card, Section } from '@/components/Section';
import { fetchDrone, fetchDroneFlights } from '@/drones/api';
import { formatAltitude, formatCoordinates, formatHeading, formatSpeed } from '@/drones/format';
import { connectivityStatusView, formatTimeAgo, operationalStatusView } from '@/drones/presentation';
import { combineIfSamePlace } from '@/drones/region';
import type { DroneDetail, DroneState, FlightSummary } from '@/drones/types';
import { useNow } from '@/drones/useNow';
import { strings } from '@/strings';
import { colors, fontSize, spacing } from '@/theme';

type Loaded = { drone: DroneDetail; flights: FlightSummary[] };

type LoadResult = { kind: 'ok'; data: Loaded } | { kind: 'notFound' } | { kind: 'error'; error: string };

export default function DroneDetailScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const [data, setData] = useState<Loaded | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);

  const apply = useCallback((result: LoadResult) => {
    if (result.kind === 'ok') {
      setData(result.data);
      setNotFound(false);
      setError(null);
    } else if (result.kind === 'notFound') {
      setData(null);
      setNotFound(true);
    } else {
      setError(result.error);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;
    void loadDrone(id).then((result) => {
      if (!cancelled) apply(result);
    });
    return () => {
      cancelled = true;
    };
  }, [id, apply]);

  const refresh = useCallback(async () => {
    setRefreshing(true);
    apply(await loadDrone(id));
    setRefreshing(false);
  }, [id, apply]);

  const retry = useCallback(async () => {
    setError(null); // back to the loading state
    apply(await loadDrone(id));
  }, [id, apply]);

  const loading = data === null && !notFound && error === null;

  return (
    <SafeAreaView style={styles.safeArea} edges={['top', 'left', 'right']}>
      {loading ? (
        <LoadingState />
      ) : notFound ? (
        <NotFoundState message={strings.droneDetail.notFound} />
      ) : data === null ? (
        <ErrorState message={error ?? strings.droneDetail.loadFailed} onRetry={() => void retry()} />
      ) : (
        <ScrollView
          contentContainerStyle={styles.content}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={() => void refresh()}
              colors={[colors.accent]}
              tintColor={colors.accent}
            />
          }
        >
          <DroneHeader drone={data.drone} />
          <View style={styles.body}>
            {error ? <InlineError message={error} /> : null}
            <CurrentState state={data.drone.state} />
            <DroneLocation drone={data.drone} />
            <RecentFlights flights={data.flights} />
          </View>
        </ScrollView>
      )}
    </SafeAreaView>
  );
}

function DroneHeader({ drone }: { drone: DroneDetail }) {
  return (
    <ScreenHeader title={drone.name} subtitle={strings.drones.serialAndModel(drone.serialNumber, drone.model)}>
      {drone.state ? <StatusBadges state={drone.state} /> : null}
    </ScreenHeader>
  );
}

function StatusBadges({ state }: { state: DroneState }) {
  const operational = operationalStatusView(state.operationalStatus);
  const connectivity = connectivityStatusView(state.connectivityStatus);

  return (
    <View style={styles.badges}>
      <Badge label={operational.label} tone={operational.tone} />
      <Badge label={connectivity.label} tone={connectivity.tone} />
    </View>
  );
}

function CurrentState({ state }: { state: DroneState | null }) {
  return (
    <Section title={strings.droneDetail.currentState}>
      <Card>{state ? <StateDetails state={state} /> : <Text style={styles.noData}>{strings.drones.noData}</Text>}</Card>
    </Section>
  );
}

function StateDetails({ state }: { state: DroneState }) {
  // Only this part ticks every second, so the map and the flight list are not re-rendered by it.
  const now = useNow();

  return (
    <>
      <BatteryBar batteryPct={state.batteryPct} />
      <InfoGrid
        items={[
          { label: strings.droneDetail.altitude, value: formatAltitude(state.altitudeM) },
          { label: strings.droneDetail.speed, value: formatSpeed(state.speedMps) },
          { label: strings.droneDetail.heading, value: formatHeading(state.headingDeg) },
          { label: strings.droneDetail.lastData, value: formatTimeAgo(state.lastReceivedAt, now) },
          {
            label: strings.droneDetail.coordinates,
            value: formatCoordinates(state.latitude, state.longitude),
            wide: true,
          },
        ]}
      />
    </>
  );
}

function DroneLocation({ drone }: { drone: DroneDetail }) {
  const { state } = drone;
  const home: MapMarker = {
    key: 'home',
    title: strings.droneDetail.homePoint,
    latitude: drone.homeLatitude,
    longitude: drone.homeLongitude,
    color: colors.status.neutral.solid,
  };
  const markers = state
    ? combineIfSamePlace(home, {
        key: 'current',
        title: strings.droneDetail.currentPosition,
        latitude: state.latitude,
        longitude: state.longitude,
        color: colors.status.info.solid,
      })
    : [home];

  return (
    <Section title={strings.droneDetail.location}>
      <DroneMap markers={markers} />
      {state ? null : <Text style={styles.caption}>{strings.drones.noData}</Text>}
    </Section>
  );
}

function RecentFlights({ flights }: { flights: FlightSummary[] }) {
  const router = useRouter();
  // An open flight shows a running duration; otherwise durations are fixed.
  const now = useNow(flights.some((f) => f.endedAt === null) ? 1000 : 60_000);

  return (
    <Section title={strings.droneDetail.recentFlights}>
      {flights.length === 0 ? (
        <Text style={styles.noData}>{strings.droneDetail.noFlights}</Text>
      ) : (
        <View style={styles.flights}>
          {flights.map((flight) => (
            <FlightRow
              key={flight.id}
              flight={flight}
              now={now}
              onPress={() =>
                router.push({
                  pathname: '/flights/[id]',
                  // The API has no single-flight endpoint; pass what the list already knows.
                  params: {
                    id: flight.id,
                    startedAt: flight.startedAt,
                    endedAt: flight.endedAt ?? '',
                    status: flight.status,
                  },
                })
              }
            />
          ))}
        </View>
      )}
    </Section>
  );
}

async function loadDrone(id: string): Promise<LoadResult> {
  try {
    const [drone, flights] = await Promise.all([fetchDrone(id), fetchDroneFlights(id)]);
    return { kind: 'ok', data: { drone, flights } };
  } catch (e) {
    if (isNotFound(e)) return { kind: 'notFound' };
    return { kind: 'error', error: describeLoadError(e, strings.droneDetail.loadFailed) };
  }
}

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  content: {
    paddingBottom: spacing.xxl,
  },
  body: {
    paddingHorizontal: spacing.lg,
    gap: spacing.xl,
  },
  badges: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing.sm,
    marginTop: spacing.xs,
  },
  noData: {
    fontSize: fontSize.body,
    color: colors.textSubtle,
  },
  caption: {
    fontSize: fontSize.caption,
    color: colors.textMuted,
  },
  flights: {
    gap: spacing.sm,
  },
});
