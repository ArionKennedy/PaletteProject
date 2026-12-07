import type { MediaSearchResult } from '@/types/mediaSearchResult';
import type { MediaLookupResult } from '@/types/mediaLookupResult';

export const LIBRARY_CATEGORIES = [
  { type: 'movie', label: 'Movies' },
  { type: 'tv', label: 'TV Shows' },
  { type: 'book', label: 'Books' },
  { type: 'game', label: 'Games' },
] as const;

export const LIBRARY_SORT_OPTIONS = [
  { value: 'recently-saved', label: 'Recently Saved' },
  { value: 'oldest-saved', label: 'Oldest Saved' },
  { value: 'title-asc', label: 'Title A–Z' },
] as const;

export type LibraryMediaType = (typeof LIBRARY_CATEGORIES)[number]['type'];
export type LibrarySort = (typeof LIBRARY_SORT_OPTIONS)[number]['value'];
export type LibraryPreviews = Record<LibraryMediaType, MediaSearchResult[]>;
export type LibraryPage = { items: MediaLookupResult[]; page: number; hasMore: boolean };
export type LibrarySavedStatus = { saved: boolean };
