import { Pressable, StyleSheet, Text, View, type StyleProp, type ViewStyle } from 'react-native';

import { colors, fontWeight, iosPressed, opacity, radius, size, spacing, typography } from '@/theme';

import { Icon, type IconName } from './Icon';

type Variant = 'primary' | 'secondary' | 'text';

type Props = {
  title: string;
  onPress: () => void;
  variant?: Variant;
  /** Leading icon; decorative, the title stays the label. */
  icon?: IconName;
  disabled?: boolean;
  style?: StyleProp<ViewStyle>;
};

/** Material 3 filled, outlined and text buttons: fully rounded, at least 48 dp high. */
export function Button({ title, onPress, variant = 'primary', icon, disabled = false, style }: Props) {
  const isPrimary = variant === 'primary';
  const labelColor = labelColors[variant];

  return (
    // The wrapper clips the Android ripple to the rounded shape.
    <View style={[styles.clip, style]}>
      <Pressable
        onPress={onPress}
        disabled={disabled}
        accessibilityRole="button"
        accessibilityState={{ disabled }}
        android_ripple={{ color: isPrimary ? colors.rippleOnAccent : colors.ripple }}
        style={({ pressed }) => [
          styles.base,
          variantStyles[variant],
          pressed && isPrimary && styles.primaryPressed,
          // Primary already darkens on both platforms; the others dim on iOS only.
          !isPrimary && iosPressed(pressed),
          disabled && styles.disabled,
        ]}
      >
        {icon ? <Icon name={icon} color={labelColor} /> : null}
        <Text style={[styles.label, { color: labelColor }]}>{title}</Text>
      </Pressable>
    </View>
  );
}

const labelColors: Record<Variant, string> = {
  primary: colors.onAccent,
  secondary: colors.text,
  text: colors.accent,
};

const styles = StyleSheet.create({
  clip: {
    borderRadius: radius.full,
    overflow: 'hidden',
  },
  base: {
    minHeight: size.touchTarget,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: spacing.sm,
    paddingHorizontal: spacing.xl,
    borderRadius: radius.full,
  },
  primaryPressed: {
    backgroundColor: colors.accentPressed,
  },
  disabled: {
    opacity: opacity.disabled,
  },
  label: {
    ...typography.body,
    fontWeight: fontWeight.semibold,
  },
});

const variantStyles = StyleSheet.create({
  primary: { backgroundColor: colors.accent },
  secondary: {
    backgroundColor: colors.surface,
    borderWidth: size.outline,
    borderColor: colors.borderStrong,
  },
  text: { paddingHorizontal: spacing.md },
});
