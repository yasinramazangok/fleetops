import { Pressable, StyleSheet, Text, View } from 'react-native';

import { connectivityStatusView, formatTimeAgo, operationalStatusView } from '@/drones/presentation';
import type { DroneState, DroneSummary } from '@/drones/types';
import { strings } from '@/strings';
import { colors, fontWeight, iosPressed, spacing, surface, typography } from '@/theme';

import { Badge } from './Badge';
import { BatteryBar } from './BatteryBar';
import { Icon } from './Icon';

type Props = { drone: DroneSummary; now: number; onPress: () => void };

/** One drone in the list: name, serial and model, then its state, or "no data" before the first telemetry. Opens the detail. */
export function DroneCard({ drone, now, onPress }: Props) {
  return (
    // The wrapper clips the Android ripple to the rounded shape.
    <View style={styles.clip}>
      <Pressable
        onPress={onPress}
        accessibilityRole="button"
        android_ripple={{ color: colors.ripple }}
        style={({ pressed }) => [styles.card, iosPressed(pressed)]}
      >
        <View style={styles.identity}>
          <Text style={styles.name}>{drone.name}</Text>
          <Text style={styles.meta} numberOfLines={2}>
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

// Status badges, battery, altitude and speed while airborne, and last seen.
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
        <View style={styles.fact}>
          {showMotion ? (
            <>
              <Icon name="elevation-rise" size="sm" />
              <Text style={styles.motion}>
                {strings.drones.altitudeAndSpeed(Math.round(state.altitudeM), Math.round(state.speedMps))}
              </Text>
            </>
          ) : null}
        </View>
        <View style={styles.fact}>
          <Icon name="clock-outline" size="sm" />
          <Text style={styles.lastSeen}>{formatTimeAgo(state.lastReceivedAt, now)}</Text>
        </View>
      </View>
    </>
  );
}

const styles = StyleSheet.create({
  clip: {
    ...surface,
    overflow: 'hidden',
  },
  card: {
    padding: spacing.lg,
    gap: spacing.md,
  },
  identity: {
    gap: spacing.xxs,
  },
  name: {
    ...typography.title,
    fontWeight: fontWeight.bold,
    color: colors.text,
  },
  meta: {
    ...typography.label,
    color: colors.textMuted,
  },
  noData: {
    ...typography.body,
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
  fact: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs,
  },
  motion: {
    ...typography.body,
    fontWeight: fontWeight.medium,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
  lastSeen: {
    ...typography.label,
    color: colors.textMuted,
    fontVariant: ['tabular-nums'],
  },
});
