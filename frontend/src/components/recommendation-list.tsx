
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
    getBookRecommendations,
} from '@/services/recommendations';

import type { MediaSearchResult } from '@/types/mediaSearchResult';

import {
    BottomTabInset,
    MaxContentWidth,
    Spacing,
} from '@/lib/theme';

const RECOMMENDATION_FILTERS = {
    movie: {
        label: 'Movies',
        description: 'movies',
        load: getMovieRecommendations,
    },
    tv: {
        label: 'TV Shows',
        description: 'TV shows',
        load: getTvRecommendations,
    },
    book: {
        label: 'Books',
        description: 'books',
        load: getBookRecommendations,
    },
};

type RecommendationMediaType = keyof typeof RECOMMENDATION_FILTERS;
type RequestStatus = 'loading' | 'refreshing' | 'idle';

const MEDIA_TYPES = Object.keys(
    RECOMMENDATION_FILTERS
) as RecommendationMediaType[];

export default function RecommendationList() {
    const theme = useTheme();

    const [selectedType, setSelectedType] =
        useState<RecommendationMediaType>('movie');

    const [recommendations, setRecommendations] =
        useState<MediaSearchResult[]>([]);

    const [status, setStatus] =
        useState<RequestStatus>('loading');

    const [error, setError] = useState<string | null>(null);

    const requestIdRef = useRef(0);

    const mediaLabel =
        RECOMMENDATION_FILTERS[selectedType].description;

    const loadRecommendations = useCallback(
        async (
            mediaType: RecommendationMediaType,
            refresh = false
        ) => {
            const requestId = ++requestIdRef.current;

            setStatus(refresh ? 'refreshing' : 'loading');
            setError(null);

            if (!refresh) {
                setRecommendations([]);
            }

            try {
                const results =
                    await RECOMMENDATION_FILTERS[mediaType].load(20);

                if (requestId === requestIdRef.current) {
                    setRecommendations(results);
                }
            } catch (err) {
                if (requestId !== requestIdRef.current) {
                    return;
                }

                console.error(
                    `[Explore] ${mediaType} request failed:`,
                    err
                );

                setRecommendations([]);

                setError(
                    err instanceof Error
                        ? err.message
                        : 'Unable to load recommendations.'
                );
            } finally {
                if (requestId === requestIdRef.current) {
                    setStatus('idle');
                }
            }
        },
        []
    );

    useFocusEffect(
        useCallback(() => {
            void loadRecommendations(selectedType);

            return () => {
                requestIdRef.current++;
            };
        }, [selectedType, loadRecommendations])
    );

    function selectMediaType(mediaType: RecommendationMediaType) {
        if (mediaType === selectedType) {
            return;
        }

        requestIdRef.current++;

        setRecommendations([]);
        setError(null);
        setStatus('loading');
        setSelectedType(mediaType);
    }

    function renderEmpty() {
        if (status === 'loading') {
            return (
                <ActivityIndicator
                    color={theme.text}
                    size="large"
                    style={styles.message}
                />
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
                    {error ||
                        `No recommendations yet. Save or review some ${mediaLabel} to build your preferences.`}
                </Text>

                {error && (
                    <Pressable
                        accessibilityRole="button"
                        onPress={() => {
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
                )}
            </View>
        );
    }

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
                    keyExtractor={item =>
                        `${item.mediaType}:${item.externalId}`
                    }
                    refreshing={status === 'refreshing'}
                    onRefresh={() => {
                        void loadRecommendations(selectedType, true);
                    }}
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

                            <View style={styles.filterContainer}>
                                {MEDIA_TYPES.map(mediaType => {
                                    const isSelected =
                                        selectedType === mediaType;

                                    return (
                                        <Pressable
                                            key={mediaType}
                                            accessibilityRole="button"
                                            accessibilityState={{
                                                selected: isSelected,
                                            }}
                                            onPress={() =>
                                                selectMediaType(mediaType)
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
                                                {RECOMMENDATION_FILTERS[mediaType].label}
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
            Platform.OS === 'web' ? 90 : Spacing.three,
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