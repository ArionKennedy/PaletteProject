import { useState } from 'react';
import { Image } from 'expo-image';
import { Star } from 'lucide-react-native';
import { Platform, Pressable, StyleSheet, View } from 'react-native';

import { ActionButton } from '@/components/action-button';
import { ReviewModal } from '@/components/review-modal';
import { Text } from '@/components/ui/text';
import { Spacing } from '@/lib/theme';
import { useTheme } from '@/hooks/use-theme';
import { getMediaConsumptionLabel, getMediaTypeLabel, type MediaLookupResult } from '@/types/mediaLookupResult';
import type { MediaReview } from '@/types/review';

type MediaLogProps = {
  item: MediaLookupResult;
  onOpen?: () => void;
  onReviewChange?: (review: MediaReview | null) => void;
};

export function MediaLogCard({ item, onOpen, onReviewChange }: MediaLogProps) {
  const theme = useTheme();
  const [reviewOpen, setReviewOpen] = useState(false);
  const isWeb = Platform.OS === 'web';
  const review = item.review ?? null;
  const rating = review?.rating;

  return (
    <>
      <View style={[styles.row, { backgroundColor: theme.backgroundElement }]}>
        <Pressable
          accessibilityLabel={`Open details for ${item.title}`}
          accessibilityRole="link"
          onPress={onOpen}
          style={({ pressed }) => [
            styles.details,
            isWeb ? styles.webDetails : styles.mobileDetails,
            pressed && styles.pressed,
          ]}>
          <View style={[styles.media, isWeb ? styles.webMedia : undefined]}>
            {item.posterUrl ? (
            <Image
              source={{ uri: item.posterUrl }}
              style={styles.poster}
              contentFit="cover"
              accessibilityLabel={`${item.title} poster`}
            />
          ) : (
            <View style={[
              styles.poster,
              styles.posterPlaceholder,
              { backgroundColor: theme.backgroundSelected },
            ]}>
              <Text variant="small" style={{ color: theme.textSecondary }}>No poster</Text>
            </View>
          )}
          <View style={styles.metadata}>
            <Text variant="h4" style={[{ color: theme.text }]}>
              {item.title}
            </Text>
            <Text variant="small" style={[{ color: theme.textSecondary }, styles.mediaType]}>
              {getMediaTypeLabel(item.mediaType)}
            </Text>
            <Text variant="small" style={{ color: theme.textSecondary }}>
              {item.releaseDate ? `Released · ${item.releaseDate}` : 'Release date unknown'}
            </Text>
            <Text variant="small" style={[styles.consumption, { color: theme.textSecondary }]}>
              {getMediaConsumptionLabel(item.mediaType)} · {item.savedAt?.slice(0, 10) ?? 'Date unknown'}
            </Text>
            </View>
          </View>

          <View style={[
            styles.review,
            isWeb ? styles.webReview : styles.mobileReview,
            isWeb
              ? { borderLeftColor: theme.backgroundSelected }
              : { borderTopColor: theme.backgroundSelected },
          ]}>
            <View style={styles.reviewHeader}>
              <View style={styles.rating}>
                <Text style={[styles.ratingLabel, { color: theme.textSecondary }]}>
                  Review
                </Text>
                <View
                  accessibilityLabel={rating ? `${rating} out of 5 stars` : 'Not rated'}
                  style={styles.ratingStars}
                >
                  {rating ? (
                    Array.from({ length: 5 }, (_, index) => (
                      <Star
                        key={index}
                        size={16}
                        color="#F5C518"
                        fill={index < rating ? '#F5C518' : 'transparent'}
                      />
                    ))
                  ) : (
                    <Text variant="small" style={{ color: theme.textSecondary }}>
                      Not rated
                    </Text>
                  )}
                </View>
              </View>
              <ActionButton
                label={review ? 'Edit review' : 'Add review'}
                variant="outline"
                backgroundColor={theme.control}
                hoverBackgroundColor={theme.controlHover}
                onPress={() => setReviewOpen(true)}
              />
            </View>
            <Text style={{ color: theme.textSecondary }} numberOfLines={5}>
              {review?.body || 'Not reviewed'}
            </Text>
          </View>
        </Pressable>
      </View>

      {reviewOpen && (
        <ReviewModal
          type={item.mediaType}
          externalId={item.externalId}
          review={review}
          onSaved={saved => onReviewChange?.(saved)}
          onRemoved={() => onReviewChange?.(null)}
          onClose={() => setReviewOpen(false)}
        />
      )}
    </>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: Platform.OS === 'web' ? 'row' : 'column',
    alignItems: Platform.OS === 'web' ? 'center' : 'stretch',
    padding: Spacing.three,
    borderRadius: Spacing.two,
    marginBottom: Spacing.two,
  },
  poster: { width: 72, height: 108, borderRadius: 4, marginTop: Spacing.one },
  posterPlaceholder: { alignItems: 'center', justifyContent: 'center', padding: Spacing.two },
  details: { flex: 1, minWidth: 0, gap: Spacing.three },
  webDetails: { flexDirection: 'row', alignItems: 'flex-start', alignSelf: 'flex-start' },
  mobileDetails: { flexDirection: 'column', alignItems: 'stretch' },
  media: { minWidth: 0, flexDirection: 'row', alignItems: 'flex-start', gap: Spacing.three },
  webMedia: { flex: 1 },
  metadata: { flex: 1, minWidth: 0, gap: 6 },
  mediaType: { marginBottom: 6 },
  consumption: { marginBottom: Platform.OS === 'web' ? 0 : Spacing.two },
  pressed: { opacity: 0.7 },
  rating: { flexDirection: 'row', alignItems: 'baseline', gap: Spacing.two },
  ratingLabel: { fontSize: 16, fontWeight: '700', lineHeight: 16 },
  ratingStars: { flexDirection: 'row', alignItems: 'center', gap: 1 },
  reviewHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    flexWrap: 'wrap',
    gap: Spacing.two,
  },
  review: {
    minWidth: 0,
    alignSelf: 'stretch',
    gap: Spacing.half,
  },
  webReview: { flex: 1.25, borderLeftWidth: 2, paddingLeft: Spacing.two },
  mobileReview: { borderTopWidth: 2, paddingTop: Spacing.two },
});
