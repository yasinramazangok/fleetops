import { StyleSheet, Text, View } from 'react-native';

import { colors, spacing, typography } from '@/theme';

import { Icon, type IconName } from './Icon';

export type InfoItem = {
  label: string;
  value: string;
  /** Decorative icon before the label. */
  icon?: IconName;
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
          <View style={styles.labelRow}>
            {item.icon ? <Icon name={item.icon} size="sm" /> : null}
            <Text style={styles.label}>{item.label}</Text>
          </View>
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
    rowGap: spacing.lg,
  },
  cell: {
    width: '50%',
    gap: spacing.xxs,
    paddingRight: spacing.sm,
  },
  wide: {
    width: '100%',
  },
  labelRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs,
  },
  label: {
    ...typography.label,
    color: colors.textMuted,
  },
  value: {
    ...typography.title,
    color: colors.text,
    fontVariant: ['tabular-nums'],
  },
});
