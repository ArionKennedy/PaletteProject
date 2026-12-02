import { useEffect, useRef } from 'react';
import { Modal, Pressable, StyleSheet, View } from 'react-native';
import ShareableMedia, { type ShareableMediaRef } from './shareable-media';
import type { MediaReview } from '@/types/review';

type ShareModalProps = {
  visible: boolean;
  title: string;
  posterUrl?: string | null;
  review?: MediaReview | null;
  onDismiss: () => void;
};

export function ShareModal({ visible, title, posterUrl, review, onDismiss }: ShareModalProps) {
  const shareableRef = useRef<ShareableMediaRef>(null);

  useEffect(() => {
    if (!visible) return;
    const t = setTimeout(async () => {
      try {
        await shareableRef.current?.share();
      } finally {
        onDismiss();
      }
    }, 100);
    return () => clearTimeout(t);
  }, [visible]);

  return (
    <Modal visible={visible} transparent animationType="fade">
      <Pressable style={styles.backdrop} onPress={onDismiss}>
        <View style={styles.cardWrapper}>
          <ShareableMedia ref={shareableRef} title={title} posterUrl={posterUrl} review={review} />
        </View>
      </Pressable>
    </Modal>
  );
}

const styles = StyleSheet.create({
  backdrop: {
    flex: 1,
    backgroundColor: 'rgba(0,0,0,0.5)',
    alignItems: 'center',
    justifyContent: 'center',
  },
  cardWrapper: {
    marginHorizontal: 32,
    borderRadius: 16,
    overflow: 'hidden',
  },
});
