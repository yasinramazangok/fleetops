// Single source of visual tokens. Light theme only.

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
  status: {
    success: { solid: '#1B8A4B', tint: '#E3F3E9', text: '#13663A' },
    warning: { solid: '#D98A00', tint: '#FDF1DC', text: '#8A5700' },
    danger: { solid: '#C62828', tint: '#FBE5E5', text: '#9B1C1C' },
    info: { solid: '#1E6FD9', tint: '#E3EDFB', text: '#16529F' },
    neutral: { solid: '#7A817B', tint: '#ECEEEC', text: '#4A504B' },
  } satisfies Record<StatusTone, ToneColors>,
} as const;

export const spacing = {
  xs: 4,
  sm: 8,
  md: 12,
  lg: 16,
  xl: 24,
  xxl: 32,
} as const;

export const radius = {
  sm: 6,
  md: 12,
  pill: 999,
} as const;

export const fontSize = {
  caption: 12,
  body: 15,
  title: 17,
  h2: 22,
  display: 32,
} as const;

export const fontWeight = {
  regular: '400',
  medium: '500',
  semibold: '600',
  bold: '700',
} as const;
