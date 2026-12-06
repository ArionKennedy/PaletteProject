import { useCallback, useRef, useState } from 'react';
import { Link, Stack, useFocusEffect, useRouter } from 'expo-router';
import { ActivityIndicator, FlatList, Platform, Pressable, StyleSheet, Text, View } from 'react-native';

import { MediaLogCard } from '@/components/media-log-card';
import { Button } from '@/components/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { LIBRARY_MESSAGES } from '@/constants/logging';
import { WEB_TAB_BAR_OFFSET } from '@/constants/moviesConstants';
import { useTheme } from '@/hooks/use-theme';
import { MaxContentWidth, Spacing } from '@/lib/theme';
import { getLibraryPage } from '@/services/library';
import { LIBRARY_SORT_OPTIONS, type LibraryMediaType, type LibraryPage } from '@/types/library';
import type { MediaReview } from '@/types/review';

export function LibraryList({ type, title }: { type: LibraryMediaType; title: string }) {
  const theme = useTheme();
  const router = useRouter();
  const [sort, setSort] = useState<(typeof LIBRARY_SORT_OPTIONS)[number]>(LIBRARY_SORT_OPTIONS[0]);
  const [result, setResult] = useState<LibraryPage | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const version = useRef(0);

  const load = useCallback(async (page = 1) => {
    const request = ++version.current;
    setLoading(true);
    setError(null);
    try {
      const data = await getLibraryPage(type, page, sort.value);
      if (request === version.current) {
        setResult(previous => page === 1 || !previous ? data : {
          ...data,
          items: [...previous.items, ...data.items.filter(item =>
            !previous.items.some(existing => existing.externalId === item.externalId))],
        });
      }
    } catch (problem) {
      if (request === version.current) setError(problem instanceof Error ? problem.message : LIBRARY_MESSAGES.listLoadFailed);
    } finally {
      if (request === version.current) setLoading(false);
    }
  }, [sort.value, type]);

  useFocusEffect(useCallback(() => {
    void load();
    return () => { version.current += 1; };
  }, [load]));

  function changeSort(selection: { value: string } | undefined) {
    const nextSort = LIBRARY_SORT_OPTIONS.find(option => option.value === selection?.value);
    if (!nextSort || nextSort === sort) return;

    version.current += 1;
    setResult(null);
    setLoading(true);
    setError(null);
    setSort(nextSort);
  }

  const updateReview = useCallback((externalId: string, review: MediaReview | null) => {
    setResult(previous => previous && {
      ...previous,
      items: previous.items.map(item =>
        item.externalId === externalId
          ? { ...item, review: review ?? undefined }
          : item),
    });
  }, []);

  const items = result?.items ?? [];
  const data = items;

  return (
    <>
      <Stack.Screen options={{ title }} />
      <FlatList
        data={data}
        keyExtractor={item => item.externalId}
        showsVerticalScrollIndicator={false}
        style={styles.list}
        contentContainerStyle={styles.content}
        ListHeaderComponent={
          <View style={styles.header}>
            {Platform.OS === 'web' && (
              <View style={styles.webHeader}>
                <Link href="/my-library" asChild>
                  <Pressable accessibilityRole="link">
                    <Text style={[styles.backText, { color: theme.textSecondary, textDecorationLine: 'underline' }]}>Back</Text>
                  </Pressable>
                </Link>
                <Text accessibilityRole="header" style={[styles.title, { color: theme.text }]}>{title}</Text>
              </View>
            )}
            <Select value={sort} onValueChange={changeSort}>
              <SelectTrigger
                accessibilityLabel="Sort by"
                style={{ borderColor: theme.border, backgroundColor: theme.control }}>
                <SelectValue placeholder="Sort by" style={{ color: theme.text }} />
              </SelectTrigger>
              <SelectContent style={{ borderColor: theme.border, backgroundColor: theme.control }}>
                {LIBRARY_SORT_OPTIONS.map(option => (
                  <SelectItem
                    key={option.value}
                    {...option}
                    className="data-[highlighted]:bg-[#2E3135] hover:bg-[#2E3135] focus:bg-[#2E3135] active:bg-[#2E3135]"
                    textStyle={{ color: theme.text }}
                  />
                ))}
              </SelectContent>
            </Select>
            {error && <Text accessibilityRole="alert" style={{ color: theme.textSecondary }}>{error}</Text>}
          </View>
        }
        renderItem={({ item }) => (
          <MediaLogCard
            item={item}
            onOpen={() =>
              router.push({
                pathname: '/my-library/[type]/[id]',
                params: { type, id: item.externalId },
              })
            }
            onReviewChange={review => updateReview(item.externalId, review)}
          />
        )}
        ListEmptyComponent={loading ? <ActivityIndicator accessibilityLabel={LIBRARY_MESSAGES.loadingList} color={theme.text} />
          : !error ? <Text style={{ color: theme.textSecondary }}>{LIBRARY_MESSAGES.emptyList}</Text> : undefined}
        ListFooterComponent={result?.hasMore ? (
          <Button variant="secondary" size="lg" disabled={loading} onPress={() => void load(result.page + 1)}>
            <Text style={{ color: theme.text }}>Load more</Text>
          </Button>
        ) : undefined}
      />
    </>
  );
}

const styles = StyleSheet.create({
  list: { flex: 1, width: '100%', maxWidth: MaxContentWidth, alignSelf: 'center' },
  content: {
    gap: Spacing.three,
    paddingHorizontal: Spacing.four,
    paddingTop: Platform.OS === 'web' ? WEB_TAB_BAR_OFFSET + Spacing.three : Spacing.three,
    paddingBottom: Spacing.four,
  },
  header: { gap: Spacing.two },
  webHeader: { gap: Spacing.two },
  backText: { fontSize: 14 },
  title: { fontSize: 28, fontWeight: '700' },
});
