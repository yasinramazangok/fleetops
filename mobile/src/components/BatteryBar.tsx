import { StyleSheet, Text, View } from 'react-native';

import { batteryIcon, batteryTone } from '@/drones/presentation';
import { strings } from '@/strings';
import { colors, fontWeight, radius, size, spacing, typography } from '@/theme';

import { Icon } from './Icon';

type Props = { batteryPct: number };

/** Battery icon, fill bar and percentage, coloured by battery tone; the value is clamped to 0–100. */
export function BatteryBar({ batteryPct }: Props) {
  const pct = Math.min(100, Math.max(0, Math.round(batteryPct)));
  const tone = batteryTone(pct);
  const toneColors = colors.status[tone];

  return (
    <View style={styles.row} accessible accessibilityLabel={`${strings.drones.battery} %${pct}`}>
      <Icon name={batteryIcon(pct)} color={toneColors.solid} />
      <View style={styles.track}>
        <View style={[styles.fill, { width: `${pct}%`, backgroundColor: toneColors.solid }]} />
      </View>
      <Text style={[styles.value, { color: tone === 'danger' ? toneColors.text : colors.text }]}>%{pct}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
  },
  track: {
    flex: 1,
    height: size.batteryTrack,
    borderRadius: radius.full,
    backgroundColor: colors.track,
    overflow: 'hidden',
  },
  fill: {
    height: '100%',
    borderRadius: radius.full,
  },
  value: {
    ...typography.body,
    minWidth: size.batteryValue,
    textAlign: 'right',
    fontWeight: fontWeight.semibold,
    fontVariant: ['tabular-nums'],
  },
});
