import { useLocalSearchParams, useRouter } from 'expo-router';
import { useCallback, useEffect, useRef, useState } from 'react';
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
import { fetchDrone, fetchDroneFlights, fetchFlightTrack } from '@/drones/api';
import { formatAltitude, formatCoordinates, formatHeading, formatSpeed } from '@/drones/format';
import { connectivityStatusView, formatTimeAgo, operationalStatusView } from '@/drones/presentation';
import { combineIfSamePlace } from '@/drones/region';
import type { DroneDetail, DroneState, FlightSummary, TrackPoint } from '@/drones/types';
import { useNow } from '@/drones/useNow';
import { useLiveState } from '@/realtime/LiveStateProvider';
import { appendTrackPoint, trackPointFromState } from '@/realtime/liveTrack';
import { strings } from '@/strings';
import { colors, spacing, typography } from '@/theme';

type Loaded = { drone: DroneDetail; flights: FlightSummary[] };

type LoadResult = { kind: 'ok'; data: Loaded } | { kind: 'notFound' } | { kind: 'error'; error: string };

/**
 * Drone detail: live state, map with home point, current position and the open flight's track, and recent
 * flights. Pull to refresh; `404` for a drone that does not exist or is not visible.
 */
export default function DroneDetailScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const [data, setData] = useState<Loaded | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  // The state shown comes from the live layer; REST responses only feed it through the version rule.
  const { states, applyDroneState } = useLiveState();
  const state = states[id] ?? null;
  // The drone's currentFlightId when the flight list was last loaded.
  const flightsLoadedFor = useRef<string | null>(null);

  // Shows a load result; a failure keeps the data already on screen.
  const apply = useCallback(
    (result: LoadResult) => {
      if (result.kind === 'ok') {
        applyDroneState(result.data.drone.state);
        flightsLoadedFor.current = result.data.drone.state?.currentFlightId ?? null;
        setData(result.data);
        setNotFound(false);
        setError(null);
      } else if (result.kind === 'notFound') {
        setData(null);
        setNotFound(true);
      } else {
        setError(result.error);
      }
    },
    [applyDroneState],
  );

  // The flight list is not pushed: reload it when a flight opens or closes.
  const currentFlightId = state?.currentFlightId ?? null;
  const loaded = data !== null;
  useEffect(() => {
    if (!loaded || flightsLoadedFor.current === currentFlightId) return;
    flightsLoadedFor.current = currentFlightId;
    let cancelled = false;
    fetchDroneFlights(id).then(
      (flights) => {
        if (!cancelled) setData((current) => (current ? { ...current, flights } : current));
      },
      (e: unknown) => {
        if (!cancelled) setError(describeLoadError(e, strings.droneDetail.loadFailed));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [id, loaded, currentFlightId]);

  useEffect(() => {
    let cancelled = false;
    void loadDrone(id).then((result) => {
      if (!cancelled) apply(result);
    });
    return () => {
      cancelled = true;
    };
  }, [id, apply]);

  const openFlight = useOpenFlightTrack(state);
  const reloadOpenFlight = openFlight.reload;

  // Pull to refresh: reloads the drone, its flights and the open flight's track together.
  const refresh = useCallback(async () => {
    setRefreshing(true);
    const [result] = await Promise.all([loadDrone(id), reloadOpenFlight()]);
    apply(result);
    setRefreshing(false);
  }, [id, apply, reloadOpenFlight]);

  // Retry after a failed first load, showing the loading state again.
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
          <DroneHeader drone={data.drone} state={state} />
          <View style={styles.body}>
            {error || openFlight.error ? <InlineError message={error ?? openFlight.error ?? ''} /> : null}
            <CurrentState state={state} />
            <DroneLocation drone={data.drone} state={state} path={openFlight.path} />
            <RecentFlights flights={data.flights} />
          </View>
        </ScrollView>
      )}
    </SafeAreaView>
  );
}

// Back header with the drone's name, serial and model, and its status badges once it has a state.
function DroneHeader({ drone, state }: { drone: DroneDetail; state: DroneState | null }) {
  return (
    <ScreenHeader title={drone.name} subtitle={strings.drones.serialAndModel(drone.serialNumber, drone.model)}>
      {state ? <StatusBadges state={state} /> : null}
    </ScreenHeader>
  );
}

// Operational and connectivity badges side by side.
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

// The "current state" section, or "no data" before the first telemetry.
function CurrentState({ state }: { state: DroneState | null }) {
  return (
    <Section title={strings.droneDetail.currentState}>
      <Card>{state ? <StateDetails state={state} /> : <Text style={styles.noData}>{strings.drones.noData}</Text>}</Card>
    </Section>
  );
}

// Battery, altitude, speed, heading, last data and coordinates of the current state.
function StateDetails({ state }: { state: DroneState }) {
  // Only this part ticks every second, so the map and the flight list are not re-rendered by it.
  const now = useNow();

  return (
    <>
      <BatteryBar batteryPct={state.batteryPct} />
      <InfoGrid
        items={[
          { label: strings.droneDetail.altitude, value: formatAltitude(state.altitudeM), icon: 'elevation-rise' },
          { label: strings.droneDetail.speed, value: formatSpeed(state.speedMps), icon: 'speedometer' },
          { label: strings.droneDetail.heading, value: formatHeading(state.headingDeg), icon: 'compass-outline' },
          {
            label: strings.droneDetail.lastData,
            value: formatTimeAgo(state.lastReceivedAt, now),
            icon: 'clock-outline',
          },
          {
            label: strings.droneDetail.coordinates,
            value: formatCoordinates(state.latitude, state.longitude),
            icon: 'crosshairs-gps',
            wide: true,
          },
        ]}
      />
    </>
  );
}

type LocationProps = {
  drone: DroneDetail;
  state: DroneState | null;
  /** The open flight's track so far; null when no flight is open or it is not loaded yet. */
  path: readonly TrackPoint[] | null;
};

// Map with the home point, the current position (one marker when both are in the same place) and the open flight's path.
function DroneLocation({ drone, state, path }: LocationProps) {
  const home: MapMarker = {
    key: 'home',
    title: strings.droneDetail.homePoint,
    latitude: drone.homeLatitude,
    longitude: drone.homeLongitude,
    color: colors.status.neutral.solid,
    icon: 'home',
  };
  const markers = state
    ? combineIfSamePlace(home, {
        key: 'current',
        title: strings.droneDetail.currentPosition,
        latitude: state.latitude,
        longitude: state.longitude,
        color: colors.status.info.solid,
        icon: 'quadcopter',
      })
    : [home];

  return (
    <Section title={strings.droneDetail.location}>
      <DroneMap markers={markers} path={path ?? undefined} />
      {state ? null : <Text style={styles.caption}>{strings.drones.noData}</Text>}
    </Section>
  );
}

// The latest flights, newest first; a row opens the flight detail with what the list already knows.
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
                    droneId: flight.droneId,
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

type OpenFlightTrack = { flightId: string; points: readonly TrackPoint[] };

type TrackLoadResult = { ok: true; points: TrackPoint[] } | { ok: false; error: string };

/**
 * The track of the drone's open flight: fetched once per flight, then extended with the drone's live
 * states. A new flight starts over; no open flight, no track.
 */
function useOpenFlightTrack(state: DroneState | null) {
  const flightId = state?.currentFlightId ?? null;
  const [loaded, setLoaded] = useState<OpenFlightTrack | null>(null);
  const [failure, setFailure] = useState<{ flightId: string; error: string } | null>(null);

  // Stores a track result together with the flight it belongs to.
  const applyTrack = useCallback((forFlight: string, result: TrackLoadResult) => {
    if (result.ok) {
      setLoaded({ flightId: forFlight, points: result.points });
      setFailure(null);
    } else {
      setFailure({ flightId: forFlight, error: result.error });
    }
  }, []);

  useEffect(() => {
    if (flightId === null) return;
    let cancelled = false;
    void loadFlightTrack(flightId).then((result) => {
      if (!cancelled) applyTrack(flightId, result);
    });
    return () => {
      cancelled = true;
    };
  }, [flightId, applyTrack]);

  // Refetches the open flight's track (pull to refresh).
  const reload = useCallback(async () => {
    if (flightId !== null) applyTrack(flightId, await loadFlightTrack(flightId));
  }, [flightId, applyTrack]);

  // Results for an earlier flight are never shown.
  const current = loaded !== null && loaded.flightId === flightId ? loaded : null;
  if (current !== null && state !== null) {
    const points = appendTrackPoint(current.points, trackPointFromState(state));
    if (points !== current.points) setLoaded({ flightId: current.flightId, points });
  }

  return {
    path: current?.points ?? null,
    error: failure !== null && failure.flightId === flightId ? failure.error : null,
    reload,
  };
}

// Fetches a track; a failure becomes a Turkish message instead of an exception.
async function loadFlightTrack(flightId: string): Promise<TrackLoadResult> {
  try {
    return { ok: true, points: await fetchFlightTrack(flightId) };
  } catch (e) {
    return { ok: false, error: describeLoadError(e, strings.droneDetail.trackLoadFailed) };
  }
}

// Fetches the drone and its flights in parallel; `404` → notFound, anything else → a Turkish error message.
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
    ...typography.body,
    color: colors.textSubtle,
  },
  caption: {
    ...typography.label,
    color: colors.textMuted,
  },
  flights: {
    gap: spacing.sm,
  },
});
