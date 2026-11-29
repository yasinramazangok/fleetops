import { StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { useLiveState } from '@/realtime/LiveStateProvider';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, spacing } from '@/theme';

/** Shown while the live connection is down; hidden while connected or connecting for the first time. */
export function ConnectionBanner() {
  const { connection } = useLiveState();
  const insets = useSafeAreaInsets();

  const message =
    connection === 'reconnecting'
      ? strings.realtime.reconnecting
      : connection === 'disconnected'
        ? strings.realtime.connectionLost
        : null;
  if (message === null) return null;

  return (
    <View style={[styles.banner, { paddingBottom: spacing.sm + insets.bottom }]} accessibilityRole="alert">
      <Text style={styles.text}>{message}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  banner: {
    paddingTop: spacing.sm,
    paddingHorizontal: spacing.lg,
    backgroundColor: colors.status.warning.tint,
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.status.warning.solid,
  },
  text: {
    fontSize: fontSize.caption,
    fontWeight: fontWeight.medium,
    color: colors.status.warning.text,
    textAlign: 'center',
  },
});
