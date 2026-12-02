import { useState } from 'react';

import MediaSearchPage from '@/components/media-search-page';
import MediaCategoryTabs from '@/components/media-category-tabs';

const SEARCH_CATEGORIES = [
    { value: 'movie', label: 'Movies' },
    { value: 'tv', label: 'TV Shows' },
    { value: 'book', label: 'Books' },
    { value: 'game', label: 'Games' },
] as const;

type SearchMediaType =
    (typeof SEARCH_CATEGORIES)[number]['value'];

export default function SearchPage() {
    const [selectedType, setSelectedType] =
        useState<SearchMediaType>('movie');

    return (
        <MediaSearchPage
            key={selectedType}
            mediaType={selectedType}
            title="Search"
            categoryTabs={
                <MediaCategoryTabs
                    tabs={SEARCH_CATEGORIES}
                    selected={selectedType}
                    onSelect={setSelectedType}
                />
            }
            getDetailHref={id => ({
                pathname: '/search/[type]/[id]',
                params: {
                    type: selectedType,
                    id,
                },
            })}
        />
    );
}