import { StyleSheet, Text, View } from 'react-native';

import { colors, fontSize, fontWeight, spacing } from '@/theme';

export type InfoItem = {
  label: string;
  value: string;
  /** Take the whole row instead of half of it. */
  wide?: boolean;
};

/** Label/value pairs, two per row. */
export function InfoGrid({ items }: { items: readonly InfoItem[] }) {
  return (
    <View style={styles.grid}>
      {items.map((item) => (
        <View
          key={item.label}
          style={[styles.cell, item.wide && styles.wide]}
          accessible
          accessibilityLabel={`${item.label}: ${item.value}`}
        >
          <Text style={styles.label}>{item.label}</Text>
          <Text style={styles.value}>{item.value}</Text>
        </View>
      ))}
    </View>
  );
}

const styles = StyleSheet.create({
  grid: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    rowGap: spacing.md,
  },
  cell: {
    width: '50%',
    gap: 2,
    paddingRight: spacing.sm,
  },
  wide: {
    width: '100%',
  },
  label: {
    fontSize: fontSize.caption,
    fontWeight: fontWeight.medium,
    color: colors.textMuted,
  },
  value: {
    fontSize: fontSize.title,
    fontWeight: fontWeight.semibold,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
});
