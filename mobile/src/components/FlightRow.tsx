import { Pressable, StyleSheet, Text, View } from 'react-native';

import { formatDateTime, formatDuration } from '@/drones/format';
import { flightDurationMs, flightStatusView } from '@/drones/presentation';
import type { FlightSummary } from '@/drones/types';
import { strings } from '@/strings';
import { colors, fontWeight, iosPressed, spacing, surface, typography } from '@/theme';

import { Badge } from './Badge';
import { Icon } from './Icon';

type Props = { flight: FlightSummary; now: number; onPress: () => void };

/** One flight in a drone's list: start time, duration (running for an open flight) and status. Opens the flight detail. */
export function FlightRow({ flight, now, onPress }: Props) {
  const status = flightStatusView(flight.status);
  const durationMs = flightDurationMs(flight.startedAt, flight.endedAt, now);
  const startedAt = formatDateTime(flight.startedAt);
  const duration = durationMs === null ? strings.flightDetail.unknown : formatDuration(durationMs);

  return (
    // The wrapper clips the Android ripple to the rounded shape.
    <View style={styles.clip}>
      <Pressable
        onPress={onPress}
        accessibilityRole="button"
        accessibilityLabel={`${startedAt}, ${duration}, ${status.label}`}
        android_ripple={{ color: colors.ripple }}
        style={({ pressed }) => [styles.row, iosPressed(pressed)]}
      >
        <Icon name="map-marker-path" />
        <View style={styles.text}>
          <Text style={styles.startedAt}>{startedAt}</Text>
          <Text style={styles.duration}>{duration}</Text>
        </View>
        <Badge label={status.label} tone={status.tone} />
        <Icon name="chevron-right" color={colors.textSubtle} />
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  clip: {
    ...surface,
    overflow: 'hidden',
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.md,
    paddingVertical: spacing.md,
    paddingLeft: spacing.lg,
    paddingRight: spacing.sm,
  },
  text: {
    flex: 1,
    gap: spacing.xxs,
  },
  startedAt: {
    ...typography.body,
    fontWeight: fontWeight.semibold,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
  duration: {
    ...typography.label,
    color: colors.textMuted,
    fontVariant: ['tabular-nums'],
  },
});
