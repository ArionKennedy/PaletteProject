import { useCallback, useRef, useState } from 'react';
import {
  ActivityIndicator,
  FlatList,
  Platform,
  Pressable,
  StyleSheet,
  Text,
  View,
} from 'react-native';

import { Link, useFocusEffect } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';

import Movie from '@/components/movie';
import { PageHeader } from '@/components/page-header';
import { useTheme } from '@/hooks/use-theme';

import {
  getMovieRecommendations,
  getTvRecommendations,
} from '@/services/recommendations';

import type { MediaSearchResult } from '@/types/mediaSearchResult';

import {
  BottomTabInset,
  MaxContentWidth,
  Spacing,
} from '@/lib/theme';

// Supported recommendation media types.
type RecommendationMediaType = 'movie' | 'tv';

// Available recommendation filters.
const RECOMMENDATION_FILTERS: {
  type: RecommendationMediaType;
  label: string;
}[] = [
  { type: 'movie', label: 'Movies' },
  { type: 'tv', label: 'TV Shows' },
];

export default function RecommendationList() {
  const theme = useTheme();

  const [selectedType, setSelectedType] =
    useState<RecommendationMediaType>('movie');

  const [recommendations, setRecommendations] =
    useState<MediaSearchResult[]>([]);

  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Identifies the most recent recommendation request.
  // Older requests cannot overwrite newer results.
  const requestIdRef = useRef(0);

  const mediaLabel =
    selectedType === 'movie' ? 'movies' : 'TV shows';

  // Retrieves recommendations for the requested media type.
  const loadRecommendations = useCallback(
    async (mediaType: RecommendationMediaType) => {
      const requestId = ++requestIdRef.current;

      try {
        setError(null);

        const results =
          mediaType === 'movie'
            ? await getMovieRecommendations(20)
            : await getTvRecommendations(20);

        // Ignore outdated responses.
        if (requestId !== requestIdRef.current) {
          return;
        }

        console.log(
          `[Explore] ${mediaType} recommendations:`,
          results,
        );

        console.log(
          `[Explore] ${mediaType} count:`,
          results.length,
        );

        setRecommendations(results);
      } catch (err) {
        if (requestId !== requestIdRef.current) {
          return;
        }

        console.error(
          `[Explore] ${mediaType} request failed:`,
          err,
        );

        setRecommendations([]);

        setError(
          err instanceof Error
            ? err.message
            : 'Unable to load recommendations.',
        );
      } finally {
        // Only the latest request may update loading state.
        if (requestId === requestIdRef.current) {
          setLoading(false);
          setRefreshing(false);
        }
      }
    },
    [],
  );

  // Reload recommendations when Explore gains focus
  // or when the selected media type changes.
  useFocusEffect(
    useCallback(() => {
      setLoading(true);
      setRecommendations([]);

      void loadRecommendations(selectedType);

      return () => {
        // Invalidate pending requests when leaving Explore
        // or switching media types.
        requestIdRef.current++;
      };
    }, [selectedType, loadRecommendations]),
  );

  // Changes the selected recommendation filter.
  const selectMediaType = (
    mediaType: RecommendationMediaType,
  ) => {
    if (mediaType === selectedType) {
      return;
    }

    requestIdRef.current++;

    setRecommendations([]);
    setError(null);
    setRefreshing(false);
    setLoading(true);
    setSelectedType(mediaType);
  };

  // Refreshes the currently selected recommendation type.
  const refresh = () => {
    setRefreshing(true);
    void loadRecommendations(selectedType);
  };

  // Displays loading, error and empty recommendation states.
  const renderEmpty = () => {
    if (loading) {
      return (
        <ActivityIndicator
          color={theme.text}
          size="large"
          style={styles.message}
        />
      );
    }

    if (error) {
      return (
        <View style={styles.emptyContainer}>
          <Text
            style={[
              styles.message,
              { color: theme.textSecondary },
            ]}
          >
            {error}
          </Text>

          <Pressable
            accessibilityRole="button"
            onPress={() => {
              setLoading(true);
              void loadRecommendations(selectedType);
            }}
            style={[
              styles.retryButton,
              { borderColor: theme.textSecondary },
            ]}
          >
            <Text style={{ color: theme.text }}>
              Try Again
            </Text>
          </Pressable>
        </View>
      );
    }

    return (
      <View style={styles.emptyContainer}>
        <Text
          style={[
            styles.message,
            { color: theme.textSecondary },
          ]}
        >
          No recommendations yet. Save or review some{' '}
          {mediaLabel} to build your preferences.
        </Text>
      </View>
    );
  };

  return (
    <SafeAreaView
      style={[
        styles.container,
        { backgroundColor: theme.background },
      ]}
    >
      <View style={styles.contentWrapper}>
        {Platform.OS !== 'web' && (
          <PageHeader title="Explore" />
        )}

        <FlatList
          style={styles.list}
          data={recommendations}
          keyExtractor={(item) =>
            `${item.mediaType}:${item.externalId}`
          }
          refreshing={refreshing}
          onRefresh={refresh}
          showsVerticalScrollIndicator={false}
          contentContainerStyle={styles.listContent}
          ListHeaderComponent={
            <View style={styles.header}>
              <Text
                style={[
                  styles.heading,
                  { color: theme.text },
                ]}
              >
                Recommended for You
              </Text>

              <Text
                style={[
                  styles.subtitle,
                  { color: theme.textSecondary },
                ]}
              >
                Discover {mediaLabel} based on your interests.
              </Text>

              {/* Recommendation media type filters. */}
              <View style={styles.filterContainer}>
                {RECOMMENDATION_FILTERS.map((filter) => {
                  const isSelected =
                    selectedType === filter.type;

                  return (
                    <Pressable
                      key={filter.type}
                      accessibilityRole="button"
                      accessibilityState={{
                        selected: isSelected,
                      }}
                      onPress={() =>
                        selectMediaType(filter.type)
                      }
                      style={({ pressed }) => [
                        styles.filterBubble,
                        {
                          backgroundColor: isSelected
                            ? theme.text
                            : theme.backgroundElement,

                          borderColor: isSelected
                            ? theme.text
                            : theme.textSecondary,
                        },
                        pressed && styles.pressed,
                      ]}
                    >
                      <Text
                        style={[
                          styles.filterText,
                          {
                            color: isSelected
                              ? theme.background
                              : theme.text,
                          },
                        ]}
                      >
                        {filter.label}
                      </Text>
                    </Pressable>
                  );
                })}
              </View>
            </View>
          }
          renderItem={({ item }) => (
            <Link
              href={{
                pathname: '/explore/[type]/[id]',
                params: {
                  type: item.mediaType,
                  id: item.externalId,
                },
              }}
              asChild
            >
              <Pressable
                accessibilityRole="link"
                accessibilityLabel={`View ${item.title}`}
                style={({ pressed }) =>
                  pressed && styles.pressed
                }
              >
                <Movie movie={item} />
              </Pressable>
            </Link>
          )}
          ListEmptyComponent={renderEmpty}
        />
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    width: '100%',
  },

  contentWrapper: {
    flex: 1,
    width: '100%',
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
  },

  list: {
    flex: 1,
  },

  listContent: {
    paddingHorizontal: Spacing.four,
    paddingTop:
      Platform.OS === 'web'
        ? 90
        : Spacing.three,
    paddingBottom:
      Platform.OS === 'web'
        ? Spacing.three
        : BottomTabInset + Spacing.three,
    gap: Spacing.three,
    flexGrow: 1,
  },

  header: {
    gap: Spacing.two,
    marginBottom: Spacing.three,
  },

  heading: {
    fontSize: 24,
    fontWeight: '700',
  },

  subtitle: {
    fontSize: 14,
  },

  filterContainer: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: Spacing.two,
    marginTop: Spacing.two,
  },

  filterBubble: {
    paddingHorizontal: 16,
    paddingVertical: 8,
    borderRadius: 24,
    borderWidth: 1,
    alignItems: 'center',
    justifyContent: 'center',
  },

  filterText: {
    fontSize: 13,
    fontWeight: '600',
  },

  emptyContainer: {
    paddingVertical: Spacing.five,
    alignItems: 'center',
    justifyContent: 'center',
  },

  message: {
    marginTop: Spacing.three,
    textAlign: 'center',
    fontSize: 14,
  },

  retryButton: {
    marginTop: Spacing.three,
    paddingHorizontal: 16,
    paddingVertical: 8,
    borderWidth: 1,
    borderRadius: 20,
  },

  pressed: {
    opacity: 0.7,
  },
});
