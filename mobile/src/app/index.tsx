import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, FlatList, RefreshControl, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ApiError } from '@/api/client';
import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/Button';
import { DroneCard } from '@/components/DroneCard';
import { StatTile } from '@/components/StatTile';
import { apiUrl } from '@/config';
import { fetchDrones } from '@/drones/api';
import { hasConnectivityIssue, isAirborne, roleLabel } from '@/drones/presentation';
import type { DroneSummary } from '@/drones/types';
import { useNow } from '@/drones/useNow';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

export default function DroneListScreen() {
  const { state: auth, signOut } = useAuth();
  const [drones, setDrones] = useState<DroneSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const now = useNow();

  const apply = useCallback((result: LoadResult) => {
    if (result.ok) {
      setDrones(result.drones);
      setError(null);
    } else {
      setError(result.error);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;
    void loadDrones().then((result) => {
      if (!cancelled) apply(result);
    });
    return () => {
      cancelled = true;
    };
  }, [apply]);

  const refresh = useCallback(async () => {
    setRefreshing(true);
    apply(await loadDrones());
    setRefreshing(false);
  }, [apply]);

  const retry = useCallback(async () => {
    setError(null); // back to the loading state
    apply(await loadDrones());
  }, [apply]);

  const loading = drones === null && error === null;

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
        <Button title={strings.drones.signOut} variant="text" onPress={() => void signOut()} />
      </View>

      {loading ? (
        <View style={styles.centered}>
          <ActivityIndicator size="large" color={colors.accent} />
        </View>
      ) : drones === null ? (
        <View style={styles.centered}>
          <Text style={styles.message}>{error ?? strings.drones.loadFailed}</Text>
          <Button title={strings.common.retry} variant="secondary" onPress={() => void retry()} />
        </View>
      ) : (
        <FlatList
          data={drones}
          keyExtractor={(drone) => drone.id}
          renderItem={({ item }) => <DroneCard drone={item} now={now} />}
          contentContainerStyle={styles.listContent}
          ItemSeparatorComponent={Separator}
          ListHeaderComponent={<ListHeader drones={drones} error={error} />}
          ListEmptyComponent={<Text style={styles.empty}>{strings.drones.empty}</Text>}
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

function ListHeader({ drones, error }: { drones: DroneSummary[]; error: string | null }) {
  const airborne = drones.filter((d) => isAirborne(d.state)).length;
  const connectivityIssues = drones.filter((d) => hasConnectivityIssue(d.state)).length;

  return (
    <View style={styles.listHeader}>
      <View style={styles.counters}>
        <StatTile label={strings.drones.counterTotal} value={drones.length} />
        <StatTile label={strings.drones.counterAirborne} value={airborne} />
        <StatTile label={strings.drones.counterConnectivityIssue} value={connectivityIssues} />
      </View>
      {error ? (
        <View style={styles.inlineError} accessibilityRole="alert">
          <Text style={styles.inlineErrorText}>{error}</Text>
        </View>
      ) : null}
    </View>
  );
}

function Separator() {
  return <View style={styles.separator} />;
}

type LoadResult = { ok: true; drones: DroneSummary[] } | { ok: false; error: string };

async function loadDrones(): Promise<LoadResult> {
  try {
    return { ok: true, drones: await fetchDrones() };
  } catch (e) {
    return { ok: false, error: describeLoadError(e) };
  }
}

function describeLoadError(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.kind === 'config') return strings.common.missingApiUrl;
    if (e.kind === 'network') return strings.common.backendUnreachable(apiUrl ?? '');
  }
  return strings.drones.loadFailed;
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
    gap: 2,
  },
  title: {
    fontSize: fontSize.display,
    fontWeight: fontWeight.bold,
    color: colors.text,
    letterSpacing: -0.5,
  },
  userLine: {
    fontSize: fontSize.body,
    color: colors.textMuted,
  },
  centered: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing.xl,
    gap: spacing.lg,
  },
  message: {
    fontSize: fontSize.body,
    color: colors.text,
    textAlign: 'center',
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
  inlineError: {
    padding: spacing.md,
    borderRadius: radius.sm,
    backgroundColor: colors.status.danger.tint,
    borderLeftWidth: 3,
    borderLeftColor: colors.status.danger.solid,
  },
  inlineErrorText: {
    fontSize: fontSize.caption,
    color: colors.status.danger.text,
  },
  separator: {
    height: spacing.md,
  },
  empty: {
    marginTop: spacing.xxl,
    fontSize: fontSize.body,
    color: colors.textMuted,
    textAlign: 'center',
  },
});
