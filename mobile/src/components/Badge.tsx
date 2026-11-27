import { StyleSheet, Text, View } from 'react-native';

import { colors, fontSize, fontWeight, radius, spacing, type StatusTone } from '@/theme';

type Props = { label: string; tone: StatusTone };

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
    gap: spacing.xs + 2,
    paddingHorizontal: spacing.sm + 2,
    paddingVertical: spacing.xs,
    borderRadius: radius.pill,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  label: {
    fontSize: fontSize.caption,
    fontWeight: fontWeight.semibold,
  },
});
