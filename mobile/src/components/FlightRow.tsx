import { Pressable, StyleSheet, Text, View } from 'react-native';

import { formatDateTime, formatDuration } from '@/drones/format';
import { flightDurationMs, flightStatusView } from '@/drones/presentation';
import type { FlightSummary } from '@/drones/types';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

import { Badge } from './Badge';

type Props = { flight: FlightSummary; now: number; onPress: () => void };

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
        style={styles.row}
      >
        <View style={styles.text}>
          <Text style={styles.startedAt}>{startedAt}</Text>
          <Text style={styles.duration}>{duration}</Text>
        </View>
        <Badge label={status.label} tone={status.tone} />
        <Text style={styles.chevron}>›</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  clip: {
    borderRadius: radius.md,
    overflow: 'hidden',
    backgroundColor: colors.surface,
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.md,
    paddingVertical: spacing.md,
    paddingHorizontal: spacing.lg,
  },
  text: {
    flex: 1,
    gap: 2,
  },
  startedAt: {
    fontSize: fontSize.body,
    fontWeight: fontWeight.semibold,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
  duration: {
    fontSize: fontSize.caption,
    color: colors.textMuted,
    fontVariant: ['tabular-nums'],
  },
  chevron: {
    fontSize: fontSize.h2,
    color: colors.textSubtle,
  },
});
