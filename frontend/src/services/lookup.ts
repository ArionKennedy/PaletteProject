import { getJson } from '@/services/client';
import type { MovieLookupResult } from '@/types/movieLookupResult';
import type { TvLookupResult } from '@/types/tvLookupResult';
import type { BookLookupResult } from '@/types/bookLookupResult';
import type { GameLookupResult } from '@/types/gameLookupResult';


export function movieLookup(movieId: string, signal?: AbortSignal): Promise<MovieLookupResult> {
  return getJson<MovieLookupResult>(`/api/lookup/movie/${encodeURIComponent(movieId)}?includeLibrary=true`, signal);
}

export function tvLookup(tvId: string, signal?: AbortSignal): Promise<TvLookupResult> {
  return getJson<TvLookupResult>(`/api/lookup/tv/${encodeURIComponent(tvId)}?includeLibrary=true`, signal);
}

export function bookLookup(bookId: string, signal?: AbortSignal): Promise<BookLookupResult> {
  return getJson<BookLookupResult>(`/api/lookup/book/${encodeURIComponent(bookId)}?includeLibrary=true`, signal);
}

export function gameLookup(gameId: string, signal?: AbortSignal): Promise<GameLookupResult> {
  return getJson<GameLookupResult>(`/api/lookup/game/${encodeURIComponent(gameId)}?includeLibrary=true`, signal);
}
