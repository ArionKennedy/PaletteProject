import { useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { useTheme } from '@/hooks/use-theme';
import { Spacing } from '@/lib/theme';

type ActionButtonVariant = 'filled' | 'outline' | 'ghost';

type ActionButtonProps = {
  label: string;
  variant: ActionButtonVariant;
  onPress: () => void;
  onPressIn?: () => void;
  disabled?: boolean;
  height?: number;
  backgroundColor?: string;
  hoverBackgroundColor?: string;
};

export function ActionButton({
  label,
  variant,
  onPress,
  onPressIn,
  disabled = false,
  height,
  backgroundColor = 'rgba(0, 0, 0, 0.25)',
  hoverBackgroundColor = 'rgba(0, 0, 0, 0.4)',
}: ActionButtonProps) {
  const theme = useTheme();
  const [hovered, setHovered] = useState(false);
  const [pressed, setPressed] = useState(false);
  const highlighted = pressed || hovered;
  const textColor = variant === 'ghost' && !highlighted ? theme.textSecondary : theme.text;
  const outlineBorderColor = highlighted ? theme.borderHover : theme.border;
  const outlineBackgroundColor = highlighted ? hoverBackgroundColor : backgroundColor;

  return (
    <Pressable
      accessibilityRole="button"
      disabled={disabled}
      onHoverIn={() => setHovered(true)}
      onHoverOut={() => setHovered(false)}
      onPressIn={() => {
        setPressed(true);
        onPressIn?.();
      }}
      onPressOut={() => setPressed(false)}
      onPress={onPress}
      style={({ pressed: isPressed }) => [
        styles.pressable,
        disabled ? styles.disabled : isPressed && styles.pressed,
      ]}>
      {variant === 'outline' ? (
        <View style={[styles.outline, { borderColor: outlineBorderColor, height }]}>
          <View style={[styles.content, styles.outlineContent, { backgroundColor: outlineBackgroundColor }]}>
            <Text style={[styles.text, { color: textColor }]}>{label}</Text>
          </View>
        </View>
      ) : (
        <View
          style={[
            styles.content,
            { height },
            variant === 'filled'
              ? {
                  borderWidth: 1,
                  borderStyle: 'solid',
                  borderColor: theme.border,
                  backgroundColor: highlighted ? '#3A3D42' : theme.backgroundSelected,
                }
              : {
                  backgroundColor: highlighted ? theme.backgroundElement : 'transparent',
                },
          ]}>
          <Text style={[styles.text, { color: textColor }]}>{label}</Text>
        </View>
      )}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  pressable: {
    alignSelf: 'flex-start',
    flexShrink: 0,
  },
  content: {
    minHeight: 36,
    paddingHorizontal: Spacing.three,
    borderRadius: Spacing.two,
    alignItems: 'center',
    justifyContent: 'center',
  },
  outline: {
    borderWidth: 1,
    borderStyle: 'solid',
    borderRadius: Spacing.two,
    shadowColor: '#000000',
    shadowOpacity: 0.25,
    shadowRadius: 4,
    shadowOffset: { width: 0, height: 2 },
    elevation: 2,
  },
  outlineContent: {
    flexGrow: 1,
  },
  text: {
    fontSize: 14,
    fontWeight: '600',
  },
  pressed: {
    opacity: 0.55,
  },
  disabled: {
    opacity: 0.5,
  },
});
