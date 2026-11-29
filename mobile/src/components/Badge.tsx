import { StyleSheet, Text, View } from 'react-native';

import { colors, fontWeight, radius, size, spacing, typography, type StatusTone } from '@/theme';

type Props = { label: string; tone: StatusTone };

/** A status in a tonal container; the dot repeats the tone for a quick scan. */
export function Badge({ label, tone }: Props) {
  const toneColors = colors.status[tone];

  return (
    <View style={[styles.badge, { backgroundColor: toneColors.tint }]}>
      <View style={[styles.dot, { backgroundColor: toneColors.solid }]} />
      <Text style={[styles.label, { color: toneColors.text }]}>{label}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  badge: {
    flexDirection: 'row',
    alignItems: 'center',
    alignSelf: 'flex-start',
    gap: spacing.sm,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.xs,
    borderRadius: radius.full,
  },
  dot: {
    width: size.statusDot,
    height: size.statusDot,
    borderRadius: radius.full,
  },
  label: {
    ...typography.label,
    fontWeight: fontWeight.semibold,
  },
});
