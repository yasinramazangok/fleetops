import type { ReactNode } from 'react';
import { StyleSheet, Text, View } from 'react-native';

import { colors, spacing, surface, typography } from '@/theme';

/** A titled block of a detail screen. */
export function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <View style={styles.section}>
      <Text style={styles.title} accessibilityRole="header">
        {title}
      </Text>
      {children}
    </View>
  );
}

/** The white surface used for content inside a section. */
export function Card({ children }: { children: ReactNode }) {
  return <View style={styles.card}>{children}</View>;
}

const styles = StyleSheet.create({
  section: {
    gap: spacing.sm,
  },
  // Section headers are overlines, so they never compete with the data values below them.
  title: {
    ...typography.overline,
    color: colors.textMuted,
  },
  card: {
    ...surface,
    padding: spacing.lg,
    gap: spacing.lg,
  },
});
