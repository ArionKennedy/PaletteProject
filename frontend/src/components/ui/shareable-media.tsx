import React, { useRef, forwardRef, useImperativeHandle } from 'react';
import { View, StyleSheet, Text, Share } from 'react-native';
import { Image } from 'expo-image';
import { captureRef } from 'react-native-view-shot';
import { useTheme } from '@/hooks/use-theme';

export type ShareableMediaRef = {
  share: () => Promise<void>;
};

type ShareableMediaProps = {
  title: string;
  posterUrl?: string | null;
};

const ShareableMedia = forwardRef<ShareableMediaRef, ShareableMediaProps>(
  ({ title, posterUrl }, ref) => {
    const viewRef = useRef<View>(null);
    const theme = useTheme();
    const imageLoadedRef = useRef(!posterUrl);
    const pendingShareRef = useRef<(() => void) | null>(null);

    useImperativeHandle(ref, () => ({
      share: async () => {
        try {
          if (!imageLoadedRef.current) {
            await new Promise<void>(resolve => { pendingShareRef.current = resolve; });
          }
          const uri = await captureRef(viewRef, { format: 'png', quality: 0.7 });
          await Share.share({ url: uri, title });
        } catch (err) {
          console.error(err);
        }
      },
    }));

    const handleImageLoad = () => {
      imageLoadedRef.current = true;
      pendingShareRef.current?.();
      pendingShareRef.current = null;
    };

    return (
      <View ref={viewRef} collapsable={false} style={[styles.card, { backgroundColor: theme.background }]}>
        {posterUrl && (
          <Image source={{ uri: posterUrl }} style={styles.poster} contentFit="cover" onLoad={handleImageLoad} />
        )}
        <Text style={[styles.title, { color: theme.text }]}>{title}</Text>
      </View>
    );
  }
);

export default ShareableMedia;

const styles = StyleSheet.create({
  card: {
    padding: 20,
    alignItems: 'center',
  },
  poster: {
    width: 150,
    height: 225,
    borderRadius: 8,
    marginBottom: 12,
  },
  title: {
    fontSize: 20,
    fontWeight: '700',
    textAlign: 'center',
  },
});