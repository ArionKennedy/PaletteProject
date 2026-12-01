
import { fetchWithAuth } from '@/services/api';

import type { RecommendedMovie } from '@/types/recommendedMovie';
import type { RecommendedTv } from '@/types/recommendedTv';
import type { RecommendedBook } from '@/types/recommendedBook';
import type { MediaSearchResult } from '@/types/mediaSearchResult';

// Retrieves personalized movie recommendations.
export async function getMovieRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    const response = await fetchWithAuth(
        `/api/recommendations/movies?limit=${limit}`
    );

    if (!response.ok) {
        throw new Error(
            `Failed to load recommendations (${response.status})`
        );
    }

    const movies: RecommendedMovie[] = await response.json();

    return movies.map(movie => ({
        externalId: String(movie.tmdbMovieId),
        mediaType: 'movie',
        title: movie.title,
        releaseDate: movie.releaseDate,
        posterUrl: movie.posterPath
            ? `https://image.tmdb.org/t/p/w500${movie.posterPath}`
            : null,
    }));
}

// Retrieves personalized TV recommendations.
export async function getTvRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    const response = await fetchWithAuth(
        `/api/recommendations/tv?limit=${limit}`
    );

    if (!response.ok) {
        throw new Error(
            `Failed to load TV recommendations (${response.status})`
        );
    }

    const shows: RecommendedTv[] = await response.json();

    return shows.map(show => ({
        externalId: String(show.tmdbTvId),
        mediaType: 'tv',
        title: show.title,
        releaseDate: show.firstAirDate,
        posterUrl: show.posterPath
            ? `https://image.tmdb.org/t/p/w500${show.posterPath}`
            : null,
    }));
}

// Retrieves personalized book recommendations.
export async function getBookRecommendations(
    limit = 20
): Promise<MediaSearchResult[]> {
    const response = await fetchWithAuth(
        `/api/recommendations/books?limit=${limit}`
    );

    if (!response.ok) {
        throw new Error(
            `Failed to load book recommendations (${response.status})`
        );
    }

    const books: RecommendedBook[] = await response.json();

    return books.map(book => ({
        externalId: book.googleBooksId,
        mediaType: 'book',
        title: book.title,
        releaseDate: book.publishedDate,
        posterUrl: book.posterUrl,
    }));
}