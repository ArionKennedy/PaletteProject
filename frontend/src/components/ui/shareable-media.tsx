import React, { useRef, forwardRef, useImperativeHandle } from 'react';
import { View, StyleSheet, Text, Share } from 'react-native';
import { Image } from 'expo-image';
import { Star } from 'lucide-react-native';
import { captureRef } from 'react-native-view-shot';
import { useTheme } from '@/hooks/use-theme';
import type { MediaReview } from '@/types/review';

export type ShareableMediaRef = {
  share: () => Promise<void>;
};

type ShareableMediaProps = {
  title: string;
  posterUrl?: string | null;
  review?: MediaReview | null;
};

const ShareableMedia = forwardRef<ShareableMediaRef, ShareableMediaProps>(
  ({ title, posterUrl, review }, ref) => {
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
        {review && (
          <View style={styles.stars}>
            {[1, 2, 3, 4, 5].map(value => (
              <Star
                key={value}
                size={20}
                color="#F5C518"
                fill={value <= review.rating ? '#F5C518' : 'transparent'}
              />
            ))}
          </View>
        )}
        {review?.body && (
          <Text style={[styles.review, { color: theme.textSecondary }]}>{review.body}</Text>
        )}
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
  stars: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 2,
    marginTop: 10,
  },
  review: {
    marginTop: 8,
    fontSize: 14,
    lineHeight: 20,
    textAlign: 'center',
  },
});