// Loading, error, not-found and empty states, and the inline error shown over older data.

import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';

import { strings } from '@/strings';
import { colors, radius, size, spacing, typography } from '@/theme';

import { Button } from './Button';
import { Icon, type IconName } from './Icon';
import { ScreenHeader, useGoBack } from './ScreenHeader';

type StateMessageProps = {
  icon: IconName;
  message: string;
  action?: { title: string; onPress: () => void };
};

/** A full-area message: icon, text and an optional action. Used by every screen's error/empty state. */
export function StateMessage({ icon, message, action }: StateMessageProps) {
  return (
    <View style={styles.centered}>
      <Icon name={icon} size="xl" color={colors.textSubtle} />
      <Text style={styles.message}>{message}</Text>
      {action ? <Button title={action.title} variant="secondary" onPress={action.onPress} /> : null}
    </View>
  );
}

export function Spinner() {
  return (
    <View style={styles.centered}>
      <ActivityIndicator size="large" color={colors.accent} />
    </View>
  );
}

// The states below belong to a pushed screen and sit under its back header.

export function LoadingState() {
  return (
    <>
      <ScreenHeader />
      <Spinner />
    </>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <>
      <ScreenHeader />
      <StateMessage
        icon="alert-circle-outline"
        message={message}
        action={{ title: strings.common.retry, onPress: onRetry }}
      />
    </>
  );
}

export function NotFoundState({ message }: { message: string }) {
  const goBack = useGoBack();

  return (
    <>
      <ScreenHeader />
      <StateMessage
        icon="file-question-outline"
        message={message}
        action={{ title: strings.navigation.back, onPress: goBack }}
      />
    </>
  );
}

/** A failed refresh while older data stays on screen. */
export function InlineError({ message }: { message: string }) {
  return (
    <View style={styles.inlineError} accessibilityRole="alert">
      <Icon name="alert-circle-outline" size="sm" color={colors.status.danger.solid} />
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
    ...typography.body,
    color: colors.text,
    textAlign: 'center',
  },
  inlineError: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: spacing.sm,
    padding: spacing.md,
    borderRadius: radius.sm,
    backgroundColor: colors.status.danger.tint,
    borderLeftWidth: size.accentBorder,
    borderLeftColor: colors.status.danger.solid,
  },
  inlineErrorText: {
    ...typography.label,
    flex: 1,
    color: colors.status.danger.text,
  },
});
