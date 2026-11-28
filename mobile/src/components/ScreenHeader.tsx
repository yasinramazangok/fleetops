import { useRouter } from 'expo-router';
import type { ReactNode } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

type Props = {
  title?: string;
  subtitle?: string;
  /** Extra content under the title, e.g. status badges. */
  children?: ReactNode;
};

/** Custom header of a pushed screen: back control, then title in the list screen's style. */
export function ScreenHeader({ title, subtitle, children }: Props) {
  return (
    <View style={styles.header}>
      <BackButton />
      {title ? (
        <View style={styles.titleBlock}>
          <Text style={styles.title} accessibilityRole="header">
            {title}
          </Text>
          {subtitle ? (
            <Text style={styles.subtitle} numberOfLines={1}>
              {subtitle}
            </Text>
          ) : null}
        </View>
      ) : null}
      {children}
    </View>
  );
}

export function useGoBack(): () => void {
  const router = useRouter();
  // A screen opened directly (deep link, reload) has nothing to go back to.
  return () => (router.canGoBack() ? router.back() : router.replace('/'));
}

function BackButton() {
  const goBack = useGoBack();

  return (
    <View style={styles.backClip}>
      <Pressable
        onPress={goBack}
        accessibilityRole="button"
        accessibilityLabel={strings.navigation.backAccessibility}
        android_ripple={{ color: colors.ripple }}
        hitSlop={spacing.sm}
        style={styles.back}
      >
        <Text style={styles.backArrow}>←</Text>
        <Text style={styles.backLabel}>{strings.navigation.back}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  header: {
    gap: spacing.sm,
    paddingHorizontal: spacing.lg,
    paddingTop: spacing.md,
    paddingBottom: spacing.md,
  },
  backClip: {
    alignSelf: 'flex-start',
    marginLeft: -spacing.sm,
    borderRadius: radius.pill,
    overflow: 'hidden',
  },
  back: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs,
    minHeight: 40,
    paddingHorizontal: spacing.sm,
  },
  backArrow: {
    fontSize: fontSize.title,
    fontWeight: fontWeight.semibold,
    color: colors.accent,
  },
  backLabel: {
    fontSize: fontSize.body,
    fontWeight: fontWeight.semibold,
    color: colors.accent,
  },
  titleBlock: {
    gap: 2,
  },
  title: {
    fontSize: fontSize.display,
    fontWeight: fontWeight.bold,
    color: colors.text,
    letterSpacing: -0.5,
  },
  subtitle: {
    fontSize: fontSize.body,
    color: colors.textMuted,
  },
});
