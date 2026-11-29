import { useRouter } from 'expo-router';
import type { ReactNode } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { strings } from '@/strings';
import { colors, fontWeight, iosPressed, radius, size, spacing, typography } from '@/theme';

import { Icon } from './Icon';

type Props = {
  title?: string;
  subtitle?: string;
  /** Extra content under the title, e.g. status badges. */
  children?: ReactNode;
};

/** Custom header of a pushed screen: back control, then a headline title (Material 3 medium top app bar). */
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
            <Text style={styles.subtitle} numberOfLines={2}>
              {subtitle}
            </Text>
          ) : null}
        </View>
      ) : null}
      {children}
    </View>
  );
}

/** Goes back, or to the drone list when there is nothing to go back to. */
export function useGoBack(): () => void {
  const router = useRouter();
  // A screen opened directly (deep link, reload) has nothing to go back to.
  return () => (router.canGoBack() ? router.back() : router.replace('/'));
}

// The back control: arrow and label, a 48 dp touch target.
function BackButton() {
  const goBack = useGoBack();

  return (
    <View style={styles.backClip}>
      <Pressable
        onPress={goBack}
        accessibilityRole="button"
        accessibilityLabel={strings.navigation.backAccessibility}
        android_ripple={{ color: colors.ripple }}
        style={({ pressed }) => [styles.back, iosPressed(pressed)]}
      >
        <Icon name="arrow-left" size="lg" color={colors.accent} />
        <Text style={styles.backLabel}>{strings.navigation.back}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  header: {
    gap: spacing.sm,
    paddingHorizontal: spacing.lg,
    paddingTop: spacing.sm,
    paddingBottom: spacing.md,
  },
  // Pulled left so the arrow, not the ripple's edge, lines up with the title.
  backClip: {
    alignSelf: 'flex-start',
    marginLeft: -spacing.md,
    borderRadius: radius.full,
    overflow: 'hidden',
  },
  back: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs,
    minHeight: size.touchTarget,
    paddingLeft: spacing.md,
    paddingRight: spacing.lg,
  },
  backLabel: {
    ...typography.body,
    fontWeight: fontWeight.semibold,
    color: colors.accent,
  },
  titleBlock: {
    gap: spacing.xxs,
  },
  title: {
    ...typography.headline,
    color: colors.text,
  },
  subtitle: {
    ...typography.body,
    color: colors.textMuted,
  },
});
