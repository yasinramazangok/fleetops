import { StyleSheet, Text, View } from 'react-native';

import { batteryTone } from '@/drones/presentation';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

type Props = { batteryPct: number };

export function BatteryBar({ batteryPct }: Props) {
  const pct = Math.min(100, Math.max(0, Math.round(batteryPct)));
  const tone = batteryTone(pct);
  const toneColors = colors.status[tone];

  return (
    <View
      style={styles.row}
      accessible
      accessibilityLabel={`${strings.drones.battery} %${pct}`}
    >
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
    gap: spacing.md,
  },
  track: {
    flex: 1,
    height: 6,
    borderRadius: radius.pill,
    backgroundColor: colors.track,
    overflow: 'hidden',
  },
  fill: {
    height: '100%',
    borderRadius: radius.pill,
  },
  value: {
    minWidth: 44,
    textAlign: 'right',
    fontSize: fontSize.body,
    fontWeight: fontWeight.semibold,
    fontVariant: ['tabular-nums'],
  },
});
