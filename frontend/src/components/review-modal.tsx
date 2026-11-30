import { useEffect, useRef, useState } from 'react';
import {
  Animated,
  Keyboard,
  Modal,
  Platform,
  Pressable,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { AlertCircleIcon, Star } from 'lucide-react-native';

import { ActionButton } from '@/components/action-button';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { useTheme } from '@/hooks/use-theme';
import { Spacing } from '@/lib/theme';
import { deleteReview, saveReview } from '@/services/reviews';
import type { LibraryMediaType } from '@/types/library';
import type { MediaReview } from '@/types/review';

const STARS = [1, 2, 3, 4, 5];

type ReviewModalProps = {
  type: LibraryMediaType;
  externalId: string;
  review: MediaReview | null;
  onSaved: (review: MediaReview) => void;
  onRemoved: () => void;
  onClose: () => void;
};

export function ReviewModal({
  type,
  externalId,
  review,
  onSaved,
  onRemoved,
  onClose,
}: ReviewModalProps) {
  const theme = useTheme();
  const [draftRating, setDraftRating] = useState<number | null>(review?.rating ?? null);
  const [draftBody, setDraftBody] = useState(review?.body ?? '');
  const [hoveredRating, setHoveredRating] = useState<number | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [focused, setFocused] = useState(false);
  const [editingExisting] = useState(review !== null);
  const savingRef = useRef(false);
  const [translateY] = useState(() => new Animated.Value(0));

  useEffect(() => {
    if (Platform.OS !== 'ios') return;

    const show = Keyboard.addListener('keyboardWillShow', event => {
      Animated.timing(translateY, {
        toValue: -event.endCoordinates.height / 2,
        duration: event.duration ?? 250,
        useNativeDriver: true,
      }).start();
    });
    const hide = Keyboard.addListener('keyboardWillHide', event => {
      Animated.timing(translateY, {
        toValue: 0,
        duration: event.duration ?? 250,
        useNativeDriver: true,
      }).start();
    });

    return () => {
      show.remove();
      hide.remove();
    };
  }, [translateY]);

  function close() {
    if (!saving) onClose();
  }

  async function save() {
    if (savingRef.current) return;
    if (draftRating === null) {
      setError('A rating is required.');
      return;
    }

    savingRef.current = true;
    setSaving(true);
    setError(null);
    try {
      const result = await saveReview(type, externalId, {
        rating: draftRating,
        body: draftBody.trim() || undefined,
      });
      savingRef.current = false;
      setSaving(false);
      onSaved(result);
      onClose();
    } catch (problem) {
      savingRef.current = false;
      setError(problem instanceof Error ? problem.message : 'Could not save your rating or review.');
      setSaving(false);
    }
  }

  async function remove() {
    if (saving) return;
    setSaving(true);
    setError(null);
    try {
      await deleteReview(type, externalId);
      setSaving(false);
      onRemoved();
      onClose();
    } catch (problem) {
      setError(problem instanceof Error ? problem.message : 'Could not remove your rating or review.');
      setSaving(false);
    }
  }

  return (
    <Modal
      animationType="fade"
      transparent
      visible
      onRequestClose={close}>
      <View style={styles.root}>
      <View style={styles.overlay}>
        <Pressable
          accessibilityLabel="Close review dialog"
          accessibilityRole="button"
          onPress={close}
          style={StyleSheet.absoluteFill}
        />
        <Animated.View
          style={[
            styles.modal,
            { backgroundColor: theme.backgroundElement, transform: [{ translateY }] },
          ]}>
          <Text accessibilityRole="header" style={[styles.title, { color: theme.text }]}>
            Rate & review
          </Text>

          <View style={styles.stars}>
            {STARS.map(value => {
              const previewRating = hoveredRating ?? draftRating;
              const selected = previewRating !== null && value <= previewRating;
              return (
                <Pressable
                  key={value}
                  accessibilityRole="button"
                  accessibilityLabel={`${value} out of 5 stars`}
                  accessibilityState={{ selected, disabled: saving }}
                  disabled={saving}
                  hitSlop={4}
                  onHoverIn={() => {
                    if (!saving) setHoveredRating(value);
                  }}
                  onHoverOut={() => {
                    if (!saving) setHoveredRating(null);
                  }}
                  onPress={() => setDraftRating(value)}
                  style={({ pressed }) => pressed && styles.pressed}>
                  <Star size={34} color="#F5C518" fill={selected ? '#F5C518' : 'transparent'} />
                </Pressable>
              );
            })}
          </View>

          <TextInput
            accessibilityLabel="Review"
            editable={!saving}
            multiline
            onBlur={Platform.OS === 'web' ? () => setFocused(false) : undefined}
            onChangeText={setDraftBody}
            onFocus={Platform.OS === 'web' ? () => setFocused(true) : undefined}
            placeholder="Write a review (optional)"
            placeholderTextColor={theme.textSecondary}
            style={[
              styles.input,
              {
                backgroundColor: theme.backgroundSelected,
                color: theme.text,
              },
              focused && Platform.OS === 'web' && {
                outlineWidth: 1.5,
                outlineStyle: 'solid',
                outlineColor: theme.border,
              },
            ]}
            textAlignVertical="top"
            value={draftBody}
          />

          {error && (
            <Alert
              variant="destructive"
              icon={AlertCircleIcon}
              style={{ backgroundColor: theme.backgroundElement, borderColor: theme.border }}>
              <AlertTitle>Unable to {editingExisting ? 'update' : 'save'} review</AlertTitle>
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}

          <View style={styles.buttons}>
            {editingExisting && (
              <ActionButton
                label="Remove"
                variant="ghost"
                onPress={() => void remove()}
                disabled={saving}
              />
            )}
            <View style={styles.spacer} />
            <ActionButton label="Cancel" variant="ghost" onPress={close} disabled={saving} />
            <ActionButton
              label={editingExisting ? 'Update' : 'Save'}
              variant="filled"
              onPress={() => void save()}
              onPressIn={() => void save()}
              disabled={saving}
            />
          </View>
        </Animated.View>
      </View>
      </View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
  },
  overlay: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: Spacing.four,
    backgroundColor: 'rgba(0, 0, 0, 0.7)',
  },
  modal: {
    width: '100%',
    maxWidth: 480,
    borderRadius: Spacing.two,
    padding: Spacing.four,
    gap: Spacing.three,
  },
  title: {
    fontSize: 20,
    fontWeight: '700',
  },
  stars: {
    flexDirection: 'row',
    alignItems: 'center',
  },
  pressed: {
    opacity: 0.55,
  },
  input: {
    minHeight: 120,
    borderRadius: Spacing.two,
    padding: Spacing.three,
    fontSize: 16,
    lineHeight: 22,
    outlineWidth: 0,
    outlineColor: 'transparent',
  },
  buttons: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: Spacing.two,
  },
  spacer: {
    flex: 1,
  },
});
