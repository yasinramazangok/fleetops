import { useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { describeLoadError, isNotFound } from '@/api/loadError';
import { Badge } from '@/components/Badge';
import { DroneMap, type MapMarker } from '@/components/DroneMap';
import { InfoGrid } from '@/components/InfoGrid';
import { ScreenHeader } from '@/components/ScreenHeader';
import { ErrorState, InlineError, LoadingState, NotFoundState } from '@/components/ScreenStates';
import { Card, Section } from '@/components/Section';
import { fetchFlightTrack } from '@/drones/api';
import { formatAltitude, formatDateTime, formatDuration } from '@/drones/format';
import { flightDurationMs, flightStatusView, summarizeTrack, type TrackSummary } from '@/drones/presentation';
import { combineIfSamePlace } from '@/drones/region';
import type { FlightStatus, TrackPoint } from '@/drones/types';
import { useNow } from '@/drones/useNow';
import { useLiveState } from '@/realtime/LiveStateProvider';
import { appendTrackPoint, trackPointFromState } from '@/realtime/liveTrack';
import { strings } from '@/strings';
import { colors, spacing, typography } from '@/theme';

/** Flight facts passed by the drone detail. Missing when the screen is opened directly. */
type FlightParams = { startedAt: string | null; endedAt: string | null; status: FlightStatus | null };

type LoadResult = { kind: 'ok'; track: TrackPoint[] } | { kind: 'notFound' } | { kind: 'error'; error: string };

/**
 * Flight detail: summary figures and the track on a map. An open flight's track grows with live states, and
 * the track is reloaded once when the flight closes. `404` for an unknown flight or one of a drone the user may not see.
 */
export default function FlightDetailScreen() {
  const params = useLocalSearchParams<{
    id: string;
    droneId?: string;
    startedAt?: string;
    endedAt?: string;
    status?: string;
  }>();
  const { id } = params;
  const passed = parseFlightParams(params);
  const [track, setTrack] = useState<readonly TrackPoint[] | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);

  // The drone's live state, when the drone is known (opened from the drone detail).
  const { states } = useLiveState();
  const live = params.droneId ? (states[params.droneId] ?? null) : null;
  // An open flight whose drone has moved on from it has been closed since the list was loaded.
  const closed = passed.status === 'InProgress' && live !== null && live.currentFlightId !== id;
  // End time then falls back to the last track point.
  const flight: FlightParams = closed ? { ...passed, status: 'Completed', endedAt: null } : passed;

  // While the flight is open, every new telemetry of its drone extends the track.
  if (track !== null && live !== null && live.currentFlightId === id) {
    const extended = appendTrackPoint(track, trackPointFromState(live));
    if (extended !== track) setTrack(extended);
  }

  // Shows a load result; a failure keeps the track already on screen.
  const apply = useCallback((result: LoadResult) => {
    if (result.kind === 'ok') {
      setTrack(result.track);
      setNotFound(false);
      setError(null);
    } else if (result.kind === 'notFound') {
      setTrack(null);
      setNotFound(true);
    } else {
      setError(result.error);
    }
  }, []);

  // Loads once, and once more when the flight closes, for its complete stored track.
  useEffect(() => {
    let cancelled = false;
    void loadTrack(id).then((result) => {
      if (!cancelled) apply(result);
    });
    return () => {
      cancelled = true;
    };
  }, [id, closed, apply]);

  // Pull to refresh: reloads the stored track.
  const refresh = useCallback(async () => {
    setRefreshing(true);
    apply(await loadTrack(id));
    setRefreshing(false);
  }, [id, apply]);

  // Retry after a failed first load, showing the loading state again.
  const retry = useCallback(async () => {
    setError(null); // back to the loading state
    apply(await loadTrack(id));
  }, [id, apply]);

  const loading = track === null && !notFound && error === null;

  return (
    <SafeAreaView style={styles.safeArea} edges={['top', 'left', 'right']}>
      {loading ? (
        <LoadingState />
      ) : notFound ? (
        <NotFoundState message={strings.flightDetail.notFound} />
      ) : track === null ? (
        <ErrorState message={error ?? strings.flightDetail.loadFailed} onRetry={() => void retry()} />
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
          <ScreenHeader title={strings.flightDetail.title}>
            {flight.status ? <StatusBadge status={flight.status} /> : null}
          </ScreenHeader>
          <View style={styles.body}>
            {error ? <InlineError message={error} /> : null}
            <FlightSummarySection flight={flight} summary={summarizeTrack(track)} />
            <FlightTrack track={track} inProgress={flight.status === 'InProgress'} />
          </View>
        </ScrollView>
      )}
    </SafeAreaView>
  );
}

// The flight status badge under the header title.
function StatusBadge({ status }: { status: FlightStatus }) {
  const view = flightStatusView(status);
  return (
    <View style={styles.badges}>
      <Badge label={view.label} tone={view.tone} />
    </View>
  );
}

// Start, end, duration (running while open), point count, max altitude and battery range.
function FlightSummarySection({ flight, summary }: { flight: FlightParams; summary: TrackSummary | null }) {
  const inProgress = flight.status === 'InProgress';
  const now = useNow(inProgress ? 1000 : 60_000);

  // Prefer the flight's own times; fall back to the track's first and last points.
  const startedAt = flight.startedAt ?? summary?.firstAt ?? null;
  const endedAt = inProgress ? null : (flight.endedAt ?? summary?.lastAt ?? null);
  const durationMs =
    startedAt !== null && (inProgress || endedAt !== null) ? flightDurationMs(startedAt, endedAt, now) : null;

  const unknown = strings.flightDetail.unknown;

  return (
    <Section title={strings.flightDetail.summary}>
      <Card>
        <InfoGrid
          items={[
            {
              label: strings.flightDetail.start,
              value: startedAt ? formatDateTime(startedAt) : unknown,
              icon: 'clock-start',
            },
            {
              label: strings.flightDetail.end,
              value: inProgress ? strings.labels.flightStatus.InProgress : endedAt ? formatDateTime(endedAt) : unknown,
              icon: 'flag-checkered',
            },
            {
              label: strings.flightDetail.duration,
              value: durationMs === null ? unknown : formatDuration(durationMs),
              icon: 'timer-outline',
            },
            {
              label: strings.flightDetail.pointCount,
              value: String(summary?.pointCount ?? 0),
              icon: 'map-marker-multiple-outline',
            },
            {
              label: strings.flightDetail.maxAltitude,
              value: summary ? formatAltitude(summary.maxAltitudeM) : unknown,
              icon: 'elevation-rise',
            },
            {
              label: strings.flightDetail.battery,
              value: summary ? strings.flightDetail.batteryRange(summary.batteryStartPct, summary.batteryEndPct) : unknown,
              icon: 'battery-outline',
            },
          ]}
        />
      </Card>
    </Section>
  );
}

// The track as a line with start and end markers, or a note for an empty track.
function FlightTrack({ track, inProgress }: { track: readonly TrackPoint[]; inProgress: boolean }) {
  const first = track[0];
  const last = track[track.length - 1];

  return (
    <Section title={strings.flightDetail.track}>
      {first === undefined || last === undefined ? (
        <Text style={styles.noData}>{strings.flightDetail.emptyTrack}</Text>
      ) : (
        <DroneMap path={track} markers={trackMarkers(first, last, inProgress)} />
      )}
    </Section>
  );
}

// Start and end markers of a track, combined into one when they are in the same place.
function trackMarkers(first: TrackPoint, last: TrackPoint, inProgress: boolean): MapMarker[] {
  const start: MapMarker = {
    key: 'start',
    title: strings.flightDetail.start,
    latitude: first.latitude,
    longitude: first.longitude,
    color: colors.accent,
    icon: 'play',
  };
  // A single-point track also ends up as one combined marker.
  // An open flight ends at the drone's current position (blue); a finished one at a neutral flag.
  return combineIfSamePlace(start, {
    key: 'end',
    title: inProgress ? strings.flightDetail.lastPosition : strings.flightDetail.end,
    latitude: last.latitude,
    longitude: last.longitude,
    color: inProgress ? colors.status.info.solid : colors.status.neutral.solid,
    icon: inProgress ? 'quadcopter' : 'flag-checkered',
  });
}

const FLIGHT_STATUSES: readonly FlightStatus[] = ['InProgress', 'Completed'];

// The route params as flight facts; anything missing or malformed becomes null.
function parseFlightParams(params: { startedAt?: string; endedAt?: string; status?: string }): FlightParams {
  const validTime = (value: string | undefined) => (value && !Number.isNaN(Date.parse(value)) ? value : null);
  const status = FLIGHT_STATUSES.find((s) => s === params.status) ?? null;
  return { startedAt: validTime(params.startedAt), endedAt: validTime(params.endedAt), status };
}

// Fetches the track; `404` → notFound, anything else → a Turkish error message.
async function loadTrack(id: string): Promise<LoadResult> {
  try {
    return { kind: 'ok', track: await fetchFlightTrack(id) };
  } catch (e) {
    if (isNotFound(e)) return { kind: 'notFound' };
    return { kind: 'error', error: describeLoadError(e, strings.flightDetail.loadFailed) };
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
    marginTop: spacing.xs,
  },
  noData: {
    ...typography.body,
    color: colors.textSubtle,
  },
});
