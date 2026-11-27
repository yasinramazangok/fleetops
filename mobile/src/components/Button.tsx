import { Pressable, StyleSheet, Text, View, type StyleProp, type ViewStyle } from 'react-native';

import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

type Variant = 'primary' | 'secondary' | 'text';

type Props = {
  title: string;
  onPress: () => void;
  variant?: Variant;
  disabled?: boolean;
  style?: StyleProp<ViewStyle>;
};

export function Button({ title, onPress, variant = 'primary', disabled = false, style }: Props) {
  const isPrimary = variant === 'primary';

  return (
    // The wrapper clips the Android ripple to the rounded shape.
    <View style={[styles.clip, variant === 'text' && styles.clipText, style]}>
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
          disabled && styles.disabled,
        ]}
      >
        <Text style={[styles.label, labelStyles[variant]]}>{title}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  clip: {
    borderRadius: radius.sm,
    overflow: 'hidden',
  },
  clipText: {
    borderRadius: radius.pill,
  },
  base: {
    minHeight: 48,
    paddingHorizontal: spacing.lg,
    alignItems: 'center',
    justifyContent: 'center',
  },
  primaryPressed: {
    backgroundColor: colors.accentPressed,
  },
  disabled: {
    opacity: 0.5,
  },
  label: {
    fontSize: fontSize.body,
    fontWeight: fontWeight.semibold,
  },
});

const variantStyles = StyleSheet.create({
  primary: { backgroundColor: colors.accent },
  secondary: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.borderStrong,
    borderRadius: radius.sm,
  },
  text: { minHeight: 40, paddingHorizontal: spacing.md },
});

const labelStyles = StyleSheet.create({
  primary: { color: colors.onAccent },
  secondary: { color: colors.text },
  text: { color: colors.accent },
});
