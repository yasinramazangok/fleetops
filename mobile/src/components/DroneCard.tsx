import { Pressable, StyleSheet, Text, View } from 'react-native';

import { connectivityStatusView, formatTimeAgo, operationalStatusView } from '@/drones/presentation';
import type { DroneState, DroneSummary } from '@/drones/types';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

import { Badge } from './Badge';
import { BatteryBar } from './BatteryBar';

type Props = { drone: DroneSummary; now: number; onPress: () => void };

export function DroneCard({ drone, now, onPress }: Props) {
  return (
    // The wrapper carries the elevation and clips the Android ripple to the rounded shape.
    <View style={styles.clip}>
      <Pressable
        onPress={onPress}
        accessibilityRole="button"
        android_ripple={{ color: colors.ripple }}
        style={styles.card}
      >
        <View style={styles.identity}>
          <Text style={styles.name}>{drone.name}</Text>
          <Text style={styles.meta} numberOfLines={1}>
            {strings.drones.serialAndModel(drone.serialNumber, drone.model)}
          </Text>
        </View>

        {drone.state ? (
          <StateDetails state={drone.state} now={now} />
        ) : (
          <Text style={styles.noData}>{strings.drones.noData}</Text>
        )}
      </Pressable>
    </View>
  );
}

function StateDetails({ state, now }: { state: DroneState; now: number }) {
  const operational = operationalStatusView(state.operationalStatus);
  const connectivity = connectivityStatusView(state.connectivityStatus);
  const showMotion = state.operationalStatus !== 'Idle';

  return (
    <>
      <View style={styles.badges}>
        <Badge label={operational.label} tone={operational.tone} />
        <Badge label={connectivity.label} tone={connectivity.tone} />
      </View>

      <BatteryBar batteryPct={state.batteryPct} />

      <View style={styles.footer}>
        <Text style={styles.motion}>
          {showMotion
            ? strings.drones.altitudeAndSpeed(Math.round(state.altitudeM), Math.round(state.speedMps))
            : ''}
        </Text>
        <Text style={styles.lastSeen}>{formatTimeAgo(state.lastReceivedAt, now)}</Text>
      </View>
    </>
  );
}

const styles = StyleSheet.create({
  clip: {
    backgroundColor: colors.surface,
    borderRadius: radius.md,
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border,
    overflow: 'hidden',
    elevation: 1,
  },
  card: {
    padding: spacing.lg,
    gap: spacing.md,
  },
  identity: {
    gap: 2,
  },
  name: {
    fontSize: fontSize.title,
    fontWeight: fontWeight.bold,
    color: colors.text,
  },
  meta: {
    fontSize: fontSize.caption,
    color: colors.textMuted,
  },
  noData: {
    fontSize: fontSize.body,
    color: colors.textSubtle,
  },
  badges: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing.sm,
  },
  footer: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    paddingTop: spacing.md,
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.border,
  },
  motion: {
    fontSize: fontSize.body,
    fontWeight: fontWeight.medium,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
  lastSeen: {
    fontSize: fontSize.caption,
    color: colors.textMuted,
    fontVariant: ['tabular-nums'],
  },
});
