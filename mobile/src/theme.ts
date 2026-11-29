// Single source of visual tokens. Light theme only.
// Swiss: a few type roles, one spacing grid, colour only where it carries meaning.
// Material 3: type scale, shape scale, outlined surfaces, 48 dp touch targets.

import { Platform, StyleSheet, type TextStyle, type ViewStyle } from 'react-native';

export type StatusTone = 'success' | 'warning' | 'danger' | 'info' | 'neutral';

type ToneColors = { solid: string; tint: string; text: string };

export const colors = {
  background: '#F4F5F4',
  surface: '#FFFFFF',
  text: '#111412',
  textMuted: '#5F6660',
  textSubtle: '#8A918B',
  border: '#E1E4E1',
  borderStrong: '#C4C9C5',
  accent: '#1B8A4B',
  accentPressed: '#15703C',
  onAccent: '#FFFFFF',
  ripple: 'rgba(17, 20, 18, 0.08)',
  rippleOnAccent: 'rgba(255, 255, 255, 0.24)',
  track: '#E6E9E6',
  /** Flat brand block (sign-in). Darker than accent so white text passes AA (≈ 6.1:1). */
  brandBlock: '#15703C',
  onBrand: '#FFFFFF',
  /** Subtle tonal container on the brand block. */
  brandContainer: 'rgba(255, 255, 255, 0.16)',
  /** Native Android pins take only a hue, so neutral grey would show red; violet carries no other meaning. */
  pinFallbackNeutral: '#8E44AD',
  status: {
    success: { solid: '#1B8A4B', tint: '#E3F3E9', text: '#13663A' },
    warning: { solid: '#D98A00', tint: '#FDF1DC', text: '#8A5700' },
    danger: { solid: '#C62828', tint: '#FBE5E5', text: '#9B1C1C' },
    info: { solid: '#1E6FD9', tint: '#E3EDFB', text: '#16529F' },
    neutral: { solid: '#7A817B', tint: '#ECEEEC', text: '#4A504B' },
  } satisfies Record<StatusTone, ToneColors>,
} as const;

export const spacing = {
  xxs: 2,
  xs: 4,
  sm: 8,
  md: 12,
  lg: 16,
  xl: 24,
  xxl: 32,
} as const;

/** Material 3 shape scale. */
export const radius = {
  /** Text fields. */
  xs: 4,
  /** Tonal containers: inline errors. */
  sm: 8,
  /** Cards, tiles, maps. */
  md: 12,
  /** Buttons, badges, progress tracks. */
  full: 999,
} as const;

export const fontWeight = {
  regular: '400',
  medium: '500',
  semibold: '600',
  bold: '700',
} as const;

/** Type roles, each with one job. Override only the weight, never the size. */
export const typography = {
  /** Top-level screen title (fleet list, sign-in brand). */
  display: { fontSize: 32, lineHeight: 40, fontWeight: fontWeight.bold, letterSpacing: -0.5 },
  /** Pushed-screen title, stat value. */
  headline: { fontSize: 24, lineHeight: 32, fontWeight: fontWeight.bold, letterSpacing: -0.25 },
  /** Card title, data value. */
  title: { fontSize: 17, lineHeight: 24, fontWeight: fontWeight.semibold },
  /** Running text, controls. */
  body: { fontSize: 15, lineHeight: 22, fontWeight: fontWeight.regular },
  /** Secondary facts, data labels. */
  label: { fontSize: 12, lineHeight: 16, fontWeight: fontWeight.medium },
  /** Section headers and field labels. */
  overline: {
    fontSize: 12,
    lineHeight: 16,
    fontWeight: fontWeight.semibold,
    letterSpacing: 0.6,
    textTransform: 'uppercase',
  },
} as const satisfies Record<string, TextStyle>;

export const size = {
  touchTarget: 48,
  icon: { sm: 16, md: 20, lg: 24, xl: 48 },
  /** Tonal square holding the sign-in brand icon. */
  brandMark: 72,
  statusDot: 8,
  batteryTrack: 6,
  /** Fits "%100" so the bars line up. */
  batteryValue: 44,
  map: 240,
  mapStroke: 4,
  mapMarker: 32,
  mapMarkerBorder: 2,
  /** Outlined button and text field. */
  outline: 1,
  /** Focused text field. */
  outlineFocused: 2,
  /** Leading rule of a tonal error container. */
  accentBorder: 3,
} as const;

export type IconSize = keyof typeof size.icon;

export const layout = {
  /** Horizontal margin of every screen. */
  screenMargin: spacing.lg,
  /** Share of the window height taken by the sign-in brand block. */
  brandBlockRatio: 1 / 3,
} as const;

export const opacity = {
  /** Material 3 disabled content. */
  disabled: 0.38,
  /** iOS pressed feedback; Android uses the ripple. */
  pressed: 0.6,
} as const;

/** Pressed style for a Pressable on iOS, which ignores android_ripple. Always null on Android. */
export function iosPressed(pressed: boolean): ViewStyle | null {
  return Platform.OS === 'ios' && pressed ? { opacity: opacity.pressed } : null;
}

/** The one card surface: outlined, flat (Material 3 outlined card). */
export const surface = {
  backgroundColor: colors.surface,
  borderRadius: radius.md,
  borderWidth: StyleSheet.hairlineWidth,
  borderColor: colors.border,
} as const satisfies ViewStyle;
