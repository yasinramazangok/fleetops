import { StyleSheet, Text, View } from 'react-native';

import { colors, spacing, surface, typography, type StatusTone } from '@/theme';

type Props = {
  label: string;
  value: number;
  /** Colours the value when the count means something; neutral keeps the text colour. */
  tone?: StatusTone;
};

/** One summary counter of the drone list: a large number over its label, read out as "label: value". */
export function StatTile({ label, value, tone = 'neutral' }: Props) {
  const valueColor = tone === 'neutral' ? colors.text : colors.status[tone].text;

  return (
    <View style={styles.tile} accessible accessibilityLabel={`${label}: ${value}`}>
      <Text style={[styles.value, { color: valueColor }]}>{value}</Text>
      <Text style={styles.label} numberOfLines={2}>
        {label}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  tile: {
    ...surface,
    flex: 1,
    padding: spacing.md,
    gap: spacing.xxs,
  },
  value: {
    ...typography.headline,
    fontVariant: ['tabular-nums'],
  },
  label: {
    ...typography.label,
    color: colors.textMuted,
  },
});
