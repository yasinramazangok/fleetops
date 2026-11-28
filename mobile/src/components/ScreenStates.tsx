// Loading, error and not-found states of a pushed screen, under its back header.

import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';

import { strings } from '@/strings';
import { colors, fontSize, radius, spacing } from '@/theme';

import { Button } from './Button';
import { ScreenHeader, useGoBack } from './ScreenHeader';

export function LoadingState() {
  return (
    <>
      <ScreenHeader />
      <View style={styles.centered}>
        <ActivityIndicator size="large" color={colors.accent} />
      </View>
    </>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <>
      <ScreenHeader />
      <View style={styles.centered}>
        <Text style={styles.message}>{message}</Text>
        <Button title={strings.common.retry} variant="secondary" onPress={onRetry} />
      </View>
    </>
  );
}

export function NotFoundState({ message }: { message: string }) {
  const goBack = useGoBack();

  return (
    <>
      <ScreenHeader />
      <View style={styles.centered}>
        <Text style={styles.message}>{message}</Text>
        <Button title={strings.navigation.back} variant="secondary" onPress={goBack} />
      </View>
    </>
  );
}

/** A failed refresh while older data stays on screen. */
export function InlineError({ message }: { message: string }) {
  return (
    <View style={styles.inlineError} accessibilityRole="alert">
      <Text style={styles.inlineErrorText}>{message}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  centered: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing.xl,
    gap: spacing.lg,
  },
  message: {
    fontSize: fontSize.body,
    color: colors.text,
    textAlign: 'center',
  },
  inlineError: {
    padding: spacing.md,
    borderRadius: radius.sm,
    backgroundColor: colors.status.danger.tint,
    borderLeftWidth: 3,
    borderLeftColor: colors.status.danger.solid,
  },
  inlineErrorText: {
    fontSize: fontSize.caption,
    color: colors.status.danger.text,
  },
});
