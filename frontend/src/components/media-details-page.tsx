import { useCallback, useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Platform, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Image } from 'expo-image';
import { Link, Stack, type Href } from 'expo-router';
import { Star } from 'lucide-react-native';

import { LibraryAction } from '@/components/library-action';
import { ShareButton } from '@/components/ui/share-button';
import { ShareModal } from '@/components/ui/share-modal';
import { ActionButton } from '@/components/action-button';
import { MediaActions } from '@/components/media-actions';
import { ReviewModal } from '@/components/review-modal';

import { POSTER_ASPECT_RATIO, POSTER_WIDTH, WEB_TAB_BAR_OFFSET } from '@/constants/moviesConstants';
import { useTheme } from '@/hooks/use-theme';
import { MaxContentWidth, Spacing } from '@/lib/theme';
import { getReview } from '@/services/reviews';
import type { MediaDetail } from '@/types/mediaDetail';
import type { LibraryMediaType } from '@/types/library';
import type { MediaReview } from '@/types/review';

const STARS = [1, 2, 3, 4, 5];

function ReviewStars({ rating }: { rating: number }) {
  return (
    <View style={styles.reviewStars}>
      {STARS.map(value => (
        <Star
          key={value}
          size={20}
          color="#F5C518"
          fill={value <= rating ? '#F5C518' : 'transparent'}
        />
      ))}
    </View>
  );
}

type MediaDetailsProps = {
  metaText: string;
  errorTitle: string;
  media: MediaDetail | null;
  shareable?: boolean;
  error: string | null;
  type: LibraryMediaType;
  backHref?: Href;
};

export default function MediaDetailsPage({ metaText, errorTitle, media, shareable, error, type, backHref }: MediaDetailsProps) {
  const theme = useTheme();
  const [libraryError, setLibraryError] = useState<string | null>(null);
  const [isSaved, setIsSaved] = useState(shareable ?? false);
  const [sharing, setSharing] = useState(false);

  useEffect(() => {
    if (shareable !== undefined) setIsSaved(shareable);
  }, [shareable]);
  const externalId = media?.externalId;
  const [review, setReview] = useState<MediaReview | null>(null);
  const [reviewLoading, setReviewLoading] = useState(true);
  const [reviewError, setReviewError] = useState<string | null>(null);
  const [reviewOpen, setReviewOpen] = useState(false);
  const reviewRequest = useRef(0);

  const loadReview = useCallback(async () => {
    if (!externalId) return;

    const request = ++reviewRequest.current;
    setReview(null);
    setReviewLoading(true);
    setReviewError(null);

    try {
      const result = await getReview(type, externalId);
      if (request !== reviewRequest.current) return;
      setReview(result);
    } catch (problem) {
      if (request !== reviewRequest.current) return;
      setReviewError(problem instanceof Error ? problem.message : 'Could not load your rating or review.');
    } finally {
      if (request === reviewRequest.current) setReviewLoading(false);
    }
  }, [type, externalId]);

  useEffect(() => {
    if (!externalId) return;
    void loadReview();
    return () => { reviewRequest.current += 1; };
  }, [externalId, loadReview]);

  if (error) {
    return (
      <View style={[styles.centered, { backgroundColor: theme.background }]}>
        <Stack.Screen options={{ title: errorTitle }} />
        <Text style={{ color: theme.textSecondary }}>{error}</Text>
        {backHref && Platform.OS === 'web' && (
          <Link href={backHref} asChild>
            <Pressable accessibilityRole="link" style={styles.backButton}>
              <Text style={[styles.backText, { color: theme.textSecondary, textDecorationLine: 'underline' }]}>Back</Text>
            </Pressable>
          </Link>
        )}
      </View>
    );
  }

  if (!media) {
    return (
      <View style={[styles.centered, { backgroundColor: theme.background }]}>
        <ActivityIndicator color={theme.text} />
      </View>
    );
  }

  return (
    <>
    <ScrollView
      style={{ backgroundColor: theme.background }}
      showsVerticalScrollIndicator={false}
      contentContainerStyle={[
        styles.content,
        Platform.OS === 'web' && { paddingTop: WEB_TAB_BAR_OFFSET + Spacing.three },
      ]}>
      <Stack.Screen options={{ title: media.title }} />
      {backHref && Platform.OS === 'web' && (
        <Link href={backHref} asChild>
          <Pressable accessibilityRole="link" style={styles.backButton}>
            <Text style={[styles.backText, { color: theme.textSecondary, textDecorationLine: 'underline' }]}>Back</Text>
          </Pressable>
        </Link>
      )}

      {media.posterUrl ? (
        <Image
          source={{ uri: media.posterUrl }}
          style={styles.poster}
          contentFit="cover"
          accessibilityLabel={`${media.title} poster`}
        />
      ) : (
        <View style={[styles.poster, styles.posterPlaceholder, { backgroundColor: theme.backgroundElement }]}>
          <Text style={{ color: theme.textSecondary }}>No poster</Text>
        </View>
      )}

      <View style={styles.titleRow}>
        <Text accessibilityRole="header" style={[styles.title, { color: theme.text }]}>{media.title}</Text>
        <LibraryAction onSavedChange={setIsSaved} type={type} externalId={media.externalId} initialSaved={media.saved} onError={setLibraryError} />
        {isSaved && (
          <ShareButton onShare={async () => setSharing(true)} />
        )}
      </View>
      {libraryError && (
        <Text accessibilityRole="alert" style={{ color: theme.textSecondary }}>{libraryError}</Text>
      )}

      <Text style={[styles.meta, { color: theme.textSecondary }]}>
        {metaText}
      </Text>

      <MediaActions
        type={type}
        externalId={media.externalId}
        initialSaved={media.saved}
        showRateButton={!review && !reviewLoading && !reviewError}
        loading={reviewLoading}
        onOpenEditor={() => setReviewOpen(true)}
      />

      {reviewError && (
        <View style={styles.reviewError}>
          <Text accessibilityRole="alert" style={[styles.reviewErrorText, { color: theme.textSecondary }]}>
            {reviewError}
          </Text>
          <Pressable
            accessibilityLabel="Retry review"
            accessibilityRole="button"
            disabled={reviewLoading}
            onPress={() => void loadReview()}>
            <Text
              style={[
                styles.backText,
                { color: theme.textSecondary, textDecorationLine: 'underline' },
              ]}>
              Retry
            </Text>
          </Pressable>
        </View>
      )}

      {review && (
        <View style={[styles.reviewBlock, { backgroundColor: 'rgba(255, 255, 255, 0.05)' }]}>
          <View style={styles.reviewHeader}>
            <View
              style={[
                styles.reviewMeta,
                Platform.OS === 'web' ? styles.webReviewMeta : styles.mobileReviewMeta,
              ]}>
              <Text style={[styles.reviewLabel, { color: theme.textSecondary }]}>Your review</Text>
              <ReviewStars rating={review.rating} />
            </View>
            <ActionButton
              label="Edit review"
              variant="outline"
              backgroundColor={theme.control}
              hoverBackgroundColor={theme.controlHover}
              onPress={() => setReviewOpen(true)}
            />
          </View>
          {review.body && (
            <Text style={[styles.reviewBodyText, { color: theme.text }]}>{review.body}</Text>
          )}
        </View>
      )}

      <Text style={[styles.description, { color: theme.text }]}>
        {media.description || 'No description available.'}
      </Text>

      {reviewOpen && !reviewLoading && !reviewError && (
        <ReviewModal
          type={type}
          externalId={media.externalId}
          review={review}
          onSaved={setReview}
          onRemoved={() => setReview(null)}
          onClose={() => setReviewOpen(false)}
        />
      )}
    </ScrollView>

    <ShareModal
      visible={sharing}
      title={media.title}
      posterUrl={media.posterUrl}
      onDismiss={() => setSharing(false)}
    />
    </>
  );
}

const styles = StyleSheet.create({
  backButton: { alignSelf: 'flex-start', flexGrow: 0 },
  backText: { fontSize: 14 },
  reviewError: {
    alignSelf: 'stretch',
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
  },
  reviewErrorText: { flexShrink: 1, textAlign: 'center' },
  centered: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: Spacing.four,
  },
  content: {
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    alignItems: 'center',
    gap: Spacing.three,
    padding: Spacing.four,
  },
  poster: {
    width: POSTER_WIDTH,
    aspectRatio: POSTER_ASPECT_RATIO,
    borderRadius: Spacing.two,
  },
  posterPlaceholder: {
    alignItems: 'center',
    justifyContent: 'center',
  },
  title: {
    fontSize: 24,
    fontWeight: '700',
    textAlign: 'center',
  },
  meta: {
    fontSize: 14,
  },
  reviewBlock: {
    alignSelf: 'stretch',
    borderRadius: Spacing.two,
    padding: Spacing.three,
    gap: Spacing.two,
  },
  reviewHeader: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    justifyContent: 'space-between',
    flexWrap: 'nowrap',
    gap: Spacing.two,
  },
  reviewMeta: {
    flexShrink: 1,
    minWidth: 0,
    gap: Spacing.two,
  },
  webReviewMeta: {
    flexDirection: 'row',
    alignItems: 'center',
  },
  mobileReviewMeta: {
    flexDirection: 'column',
    alignItems: 'flex-start',
  },
  reviewLabel: {
    fontSize: 16,
    fontWeight: '600',
  },
  reviewStars: {
    flexDirection: 'row',
    alignItems: 'center',
  },
  reviewBodyText: {
    fontSize: 16,
    lineHeight: 24,
  },
  description: {
    fontSize: 16,
    lineHeight: 24,
    alignSelf: 'stretch',
  },
});
