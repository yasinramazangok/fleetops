import MaterialCommunityIcons from '@expo/vector-icons/MaterialCommunityIcons';
import { useFonts } from 'expo-font';
import type { ComponentProps } from 'react';

import { colors, size, type IconSize } from '@/theme';

export type IconName = ComponentProps<typeof MaterialCommunityIcons>['name'];

type Props = { name: IconName; size?: IconSize; color?: string };

/** A Material icon. Always decorative: hidden from screen readers, the text next to it carries the meaning. */
export function Icon({ name, size: iconSize = 'md', color = colors.textMuted }: Props) {
  return (
    <MaterialCommunityIcons
      name={name}
      size={size.icon[iconSize]}
      color={color}
      accessible={false}
      accessibilityElementsHidden
      importantForAccessibility="no-hide-descendants"
    />
  );
}

/** True once the icon font is loaded, for views drawn to a bitmap (map markers) that must not be captured blank. */
export function useIconFontLoaded(): boolean {
  const [loaded] = useFonts(MaterialCommunityIcons.font);
  return loaded;
}
