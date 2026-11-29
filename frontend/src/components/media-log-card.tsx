import { Image } from 'expo-image';
import { Star } from 'lucide-react-native';
import { Platform, StyleSheet, View } from 'react-native';

import { Text } from '@/components/ui/text';
import { Spacing } from '@/lib/theme';
import { useTheme } from '@/hooks/use-theme';
import { getMediaConsumptionLabel, getMediaTypeLabel, type MediaLookupResult } from '@/types/mediaLookupResult';

type MediaLogProps = {
  item: MediaLookupResult;
};

export function mediaLogCard({ item }: MediaLogProps) {
  const theme = useTheme();
  const isWeb = Platform.OS === 'web';
  const rating = item.rating;

  return (
    <View style={[styles.row, { backgroundColor: theme.backgroundElement }]}>
      <View style={[ styles.details, isWeb ? styles.webDetails : styles.mobileDetails ]}>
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
            <Text variant="small" style={{ color: theme.textSecondary }}>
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
          <View
            accessibilityLabel={item.rating ? `${item.rating} out of 5 stars` : 'Add a rating'}
            style={styles.rating}
          >
            <Text
              variant="small"
              style={[{ color: theme.textSecondary }, styles.ratingLabel]}
            >
              Review
            </Text>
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
              <Text variant="small" style={{ color: theme.textSecondary }}>Add a rating</Text>
            )}
          </View>
          <Text style={{ color: theme.textSecondary }} numberOfLines={5}>
            {item.review || 'Write a review'}
          </Text>
        </View>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: Platform.OS === 'web' ? 'center' : 'flex-start',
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
  rating: { flexDirection: 'row', alignItems: 'center', gap: 1 },
  ratingLabel: { marginRight: Spacing.two },
  review: {
    minWidth: 0,
    alignSelf: 'stretch',
    gap: Spacing.half,
  },
  webReview: { flex: 1.25, borderLeftWidth: 2, paddingLeft: Spacing.two },
  mobileReview: { borderTopWidth: 2, paddingTop: Spacing.two },
});
