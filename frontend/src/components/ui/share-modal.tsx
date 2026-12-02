import { useEffect } from 'react';
import { Modal, Pressable, StyleSheet, View } from 'react-native';
import type { ReactNode, RefObject } from 'react';

type ShareModalProps = {
  visible: boolean;
  shareableRef: RefObject<{ share: () => Promise<void> } | null>;
  onDismiss: () => void;
  children: ReactNode;
};

export function ShareModal({ visible, shareableRef, onDismiss, children }: ShareModalProps) {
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
    <Modal visible={visible} transparent animationType="fade" onRequestClose={onDismiss}>
      <Pressable style={styles.backdrop} onPress={onDismiss}>
        <View style={styles.cardWrapper}>
          {children}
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
