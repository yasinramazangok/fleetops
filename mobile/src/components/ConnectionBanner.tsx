import { StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { useLiveState } from '@/realtime/LiveStateProvider';
import { strings } from '@/strings';
import { colors, fontWeight, spacing, typography } from '@/theme';

import { Icon, type IconName } from './Icon';

/** Shown while the live connection is down; hidden while connected or connecting for the first time. */
export function ConnectionBanner() {
  const { connection } = useLiveState();
  const insets = useSafeAreaInsets();

  const content: { icon: IconName; message: string } | null =
    connection === 'reconnecting'
      ? { icon: 'sync', message: strings.realtime.reconnecting }
      : connection === 'disconnected'
        ? { icon: 'wifi-off', message: strings.realtime.connectionLost }
        : null;
  if (content === null) return null;

  return (
    <View style={[styles.banner, { paddingBottom: spacing.sm + insets.bottom }]} accessibilityRole="alert">
      <Icon name={content.icon} size="sm" color={colors.status.warning.text} />
      <Text style={styles.text}>{content.message}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  banner: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
    paddingTop: spacing.sm,
    paddingHorizontal: spacing.lg,
    backgroundColor: colors.status.warning.tint,
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.status.warning.solid,
  },
  text: {
    ...typography.label,
    flex: 1,
    fontWeight: fontWeight.semibold,
    color: colors.status.warning.text,
  },
});
