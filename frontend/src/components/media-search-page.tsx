import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';

import {
    ActivityIndicator,
    FlatList,
    Platform,
    Pressable,
    StyleSheet,
    Text,
    View,
    type ListRenderItem,
} from 'react-native';

import { SafeAreaView } from 'react-native-safe-area-context';
import { Link, type Href } from 'expo-router';

import Movie from '@/components/movie';
import SearchBar from '@/components/searchBar';
import { PageHeader } from '@/components/page-header';
import { useTheme } from '@/hooks/use-theme';

import {
    MaxContentWidth,
    Spacing,
} from '@/lib/theme';

import { mediaSearch } from '@/services/search';
import { recordSearchSelection } from '@/services/recommendation-interactions';
import type { MediaSearchResult } from '@/types/mediaSearchResult';

type MediaSearchProps = {
    mediaType: string;
    title: string;
    categoryTabs?: ReactNode;
    getDetailHref: (id: string) => Href;
};

export default function MediaSearchPage({
    mediaType,
    title,
    categoryTabs,
    getDetailHref,
}: MediaSearchProps) {
    const theme = useTheme();

    const [searchResults, setSearchResults] =
        useState<MediaSearchResult[]>([]);

    const [hasSearched, setHasSearched] = useState(false);
    const [isLoading, setIsLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const abortRef = useRef<AbortController | null>(null);

    useEffect(() => {
        return () => {
            abortRef.current?.abort();
            abortRef.current = null;
        };
    }, []);

    async function searchMedia(query: string) {
        abortRef.current?.abort();

        const controller = new AbortController();
        abortRef.current = controller;

        setIsLoading(true);
        setError(null);

        try {
            const results = await mediaSearch(
                mediaType,
                query,
                controller.signal
            );

            if (
                abortRef.current !== controller ||
                controller.signal.aborted
            ) {
                return;
            }

            setSearchResults(results);
            setHasSearched(true);
        } catch (e) {
            if (
                abortRef.current !== controller ||
                controller.signal.aborted ||
                (e as Error).name === 'AbortError'
            ) {
                return;
            }

            setError((e as Error).message);
            setSearchResults([]);
        } finally {
            if (abortRef.current === controller) {
                setIsLoading(false);
            }
        }
    }

    async function handleSearchSelection(
        item: MediaSearchResult
    ) {
        try {
            await recordSearchSelection(
                item.mediaType,
                item.externalId
            );
        } catch (error) {
            console.warn(
                'Failed to record search selection:',
                error
            );
        }
    }

    const renderItem: ListRenderItem<MediaSearchResult> = ({
        item,
    }) => (
        <Link href={getDetailHref(item.externalId)} asChild>
            <Pressable
                onPress={() => void handleSearchSelection(item)}
                accessibilityRole="link"
                accessibilityLabel={`Open details for ${item.title}`}
                style={({ pressed }) =>
                    pressed && styles.pressed
                }
            >
                <Movie movie={item} />
            </Pressable>
        </Link>
    );

    function renderEmpty() {
        if (isLoading) {
            return (
                <ActivityIndicator
                    testID="loading-indicator"
                    color={theme.text}
                    style={styles.message}
                />
            );
        }

        if (error) {
            return (
                <Text
                    style={[
                        styles.message,
                        { color: theme.textSecondary },
                    ]}
                >
                    {error}
                </Text>
            );
        }

        if (hasSearched) {
            return (
                <Text
                    style={[
                        styles.message,
                        { color: theme.textSecondary },
                    ]}
                >
                    No results found.
                </Text>
            );
        }

        return null;
    }

    return (
        <SafeAreaView
            edges={['top', 'left', 'right']}
            style={[
                styles.safeArea,
                { backgroundColor: theme.background },
            ]}
        >
            <View style={styles.contentWrapper}>
                {Platform.OS !== 'web' && (
                    <PageHeader
                        title={title}
                        titleSize={24}
                    />
                )}

                <View
                    style={[
                        styles.header,
                        Platform.OS === 'web' && styles.webHeader,
                    ]}
                >
                    {Platform.OS === 'web' && categoryTabs && (
                        <Text
                            accessibilityRole="header"
                            style={[
                                styles.heading,
                                { color: theme.text },
                            ]}
                        >
                            {title}
                        </Text>
                    )}

                    {categoryTabs}

                    <View style={styles.searchBar}>
                        <SearchBar onSubmitSearch={searchMedia} />
                    </View>
                </View>

                <FlatList
                    data={searchResults}
                    renderItem={renderItem}
                    keyExtractor={item => item.externalId}
                    ListEmptyComponent={renderEmpty}
                    keyboardShouldPersistTaps="handled"
                    showsVerticalScrollIndicator={false}
                    contentContainerStyle={styles.listContent}
                    style={styles.list}
                />
            </View>
        </SafeAreaView>
    );
}

const styles = StyleSheet.create({
    safeArea: {
        flex: 1,
        width: '100%',
    },
    contentWrapper: {
        flex: 1,
        width: '100%',
        maxWidth: MaxContentWidth,
        alignSelf: 'center',
    },
    header: {
        width: '100%',
        alignSelf: 'stretch',
        paddingHorizontal: Spacing.four,
        paddingTop: Spacing.three,
        gap: Spacing.two,
    },
    webHeader: {
        marginTop: 80,
    },
    heading: {
        fontSize: 24,
        fontWeight: '700',
    },
    searchBar: {
        width: '100%',
        alignItems: 'center',
        paddingVertical: Spacing.three,
    },
    list: {
        flex: 1,
        width: '100%',
    },
    listContent: {
        paddingBottom: Spacing.three,
        gap: Spacing.three,
        paddingHorizontal: Spacing.four,
        paddingTop: Spacing.three,
    },
    message: {
        marginTop: Spacing.five,
        textAlign: 'center',
    },
    pressed: {
        opacity: 0.7,
    },
});
