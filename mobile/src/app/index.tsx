import { useRouter } from 'expo-router';
import { useCallback, useMemo, useState } from 'react';
import { FlatList, RefreshControl, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/Button';
import { DroneCard } from '@/components/DroneCard';
import { InlineError, Spinner, StateMessage } from '@/components/ScreenStates';
import { StatTile } from '@/components/StatTile';
import { counterTone, fleetCounters, roleLabel } from '@/drones/presentation';
import type { DroneSummary } from '@/drones/types';
import { useNow } from '@/drones/useNow';
import { useLiveState } from '@/realtime/LiveStateProvider';
import { strings } from '@/strings';
import { colors, spacing, typography } from '@/theme';

/** Drone list: the user's visible drones with live state and fleet counters; pull to refresh, sign out. */
export default function DroneListScreen() {
  const { state: auth, signOut } = useAuth();
  // The live layer loads the snapshot on sign-in and keeps the states current.
  const { drones: snapshot, states, snapshotError: error, refreshSnapshot } = useLiveState();
  const [refreshing, setRefreshing] = useState(false);
  const [retrying, setRetrying] = useState(false);
  const now = useNow();
  const router = useRouter();

  const drones = useMemo(
    () => snapshot?.map((drone) => ({ ...drone, state: states[drone.id] ?? null })) ?? null,
    [snapshot, states],
  );

  // Pull to refresh: reloads the snapshot while the list stays visible.
  const refresh = useCallback(async () => {
    setRefreshing(true);
    await refreshSnapshot();
    setRefreshing(false);
  }, [refreshSnapshot]);

  // Retry after a failed first load, showing the spinner again.
  const retry = useCallback(async () => {
    setRetrying(true); // back to the loading state
    await refreshSnapshot();
    setRetrying(false);
  }, [refreshSnapshot]);

  const loading = drones === null && (error === null || retrying);

  if (auth.status !== 'signedIn') {
    return null;
  }
  const { displayName, role } = auth.session.user;

  return (
    <SafeAreaView style={styles.safeArea} edges={['top', 'left', 'right']}>
      <View style={styles.header}>
        <View style={styles.headerText}>
          <Text style={styles.title}>{strings.drones.title}</Text>
          <Text style={styles.userLine} numberOfLines={1}>
            {strings.drones.userLine(displayName, roleLabel(role))}
          </Text>
        </View>
        <Button title={strings.drones.signOut} variant="text" icon="logout" onPress={() => void signOut()} />
      </View>

      {loading ? (
        <Spinner />
      ) : drones === null ? (
        <StateMessage
          icon="alert-circle-outline"
          message={error ?? strings.drones.loadFailed}
          action={{ title: strings.common.retry, onPress: () => void retry() }}
        />
      ) : (
        <FlatList
          data={drones}
          keyExtractor={(drone) => drone.id}
          renderItem={({ item }) => (
            <DroneCard
              drone={item}
              now={now}
              onPress={() => router.push({ pathname: '/drones/[id]', params: { id: item.id } })}
            />
          )}
          contentContainerStyle={styles.listContent}
          ItemSeparatorComponent={Separator}
          ListHeaderComponent={<ListHeader drones={drones} error={error} />}
          ListEmptyComponent={<StateMessage icon="quadcopter" message={strings.drones.empty} />}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={() => void refresh()}
              colors={[colors.accent]}
              tintColor={colors.accent}
            />
          }
        />
      )}
    </SafeAreaView>
  );
}

// The three fleet counters above the list, and an inline error if the last refresh failed.
function ListHeader({ drones, error }: { drones: DroneSummary[]; error: string | null }) {
  const { total, airborne, connectivityIssues } = fleetCounters(drones);

  return (
    <View style={styles.listHeader}>
      <View style={styles.counters}>
        <StatTile label={strings.drones.counterTotal} value={total} tone={counterTone('total', total)} />
        <StatTile label={strings.drones.counterAirborne} value={airborne} tone={counterTone('airborne', airborne)} />
        <StatTile
          label={strings.drones.counterConnectivityIssue}
          value={connectivityIssues}
          tone={counterTone('connectivityIssues', connectivityIssues)}
        />
      </View>
      {error ? <InlineError message={error} /> : null}
    </View>
  );
}

// Vertical space between two drone cards.
function Separator() {
  return <View style={styles.separator} />;
}

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.md,
    paddingHorizontal: spacing.lg,
    paddingTop: spacing.lg,
    paddingBottom: spacing.md,
  },
  headerText: {
    flex: 1,
    gap: spacing.xxs,
  },
  title: {
    ...typography.display,
    color: colors.text,
  },
  userLine: {
    ...typography.body,
    color: colors.textMuted,
  },
  listContent: {
    paddingHorizontal: spacing.lg,
    paddingBottom: spacing.xxl,
    flexGrow: 1,
  },
  listHeader: {
    gap: spacing.md,
    marginBottom: spacing.lg,
  },
  counters: {
    flexDirection: 'row',
    gap: spacing.sm,
  },
  separator: {
    height: spacing.md,
  },
});
