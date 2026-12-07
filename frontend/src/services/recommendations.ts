
import { fetchWithAuth } from '@/services/api';

import type { RecommendedMovie } from '@/types/recommendedMovie';
import type { RecommendedTv } from '@/types/recommendedTv';
import type { RecommendedBook } from '@/types/recommendedBook';
import type { RecommendedVideoGame } from '@/types/recommendedVideoGame';
import type { MediaSearchResult } from '@/types/mediaSearchResult';

const TMDB_IMAGE_BASE_URL = 'https://image.tmdb.org/t/p/w500';

function getTmdbPosterUrl(
    posterPath: string | null
): string | null {
    return posterPath
        ? `${TMDB_IMAGE_BASE_URL}${posterPath}`
        : null;
}

async function getRecommendations<T>(
    endpoint: string,
    limit: number,
    errorMessage: string,
    mapResult: (item: T) => MediaSearchResult
): Promise<MediaSearchResult[]> {
    const response = await fetchWithAuth(
        `/api/recommendations/${endpoint}?limit=${limit}`
    );

    if (!response.ok) {
        throw new Error(`${errorMessage} (${response.status})`);
    }

    const results: T[] = await response.json();

    return results.map(mapResult);
}

export function getMovieRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    return getRecommendations<RecommendedMovie>(
        'movies',
        limit,
        'Failed to load recommendations',
        movie => ({
            externalId: String(movie.tmdbMovieId),
            mediaType: 'movie',
            title: movie.title,
            releaseDate: movie.releaseDate,
            posterUrl: getTmdbPosterUrl(movie.posterPath),
        })
    );
}

export function getTvRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    return getRecommendations<RecommendedTv>(
        'tv',
        limit,
        'Failed to load TV recommendations',
        show => ({
            externalId: String(show.tmdbTvId),
            mediaType: 'tv',
            title: show.title,
            releaseDate: show.firstAirDate,
            posterUrl: getTmdbPosterUrl(show.posterPath),
        })
    );
}

export function getBookRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    return getRecommendations<RecommendedBook>(
        'books',
        limit,
        'Failed to load book recommendations',
        book => ({
            externalId: book.googleBooksId,
            mediaType: 'book',
            title: book.title,
            releaseDate: book.publishedDate,
            posterUrl: book.posterUrl,
        })
    );
}

export function getVideoGameRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    return getRecommendations<RecommendedVideoGame>(
        'games',
        limit,
        'Failed to load game recommendations',
        game => ({
            externalId: String(game.igdbVideoGameId),
            mediaType: 'game',
            title: game.title,
            releaseDate: game.releaseDate,
            posterUrl: game.coverImageUrl,
        })
    );
}
