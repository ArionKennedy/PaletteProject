import { LOGGING_REQUEST_TIMEOUT_MS } from '@/constants/logging';
import { fetchWithAuth } from '@/services/api';
import type { LibraryMediaType } from '@/types/library';
import type { MediaReview } from '@/types/review';

const REVIEWS_PATH = '/api/me/reviews';

async function requestReview<T>(
  path: string,
  method: 'GET' | 'POST' | 'DELETE',
  body?: MediaReview,
): Promise<T> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), LOGGING_REQUEST_TIMEOUT_MS);

  try {
    const response = await fetchWithAuth(path, {
      method,
      signal: controller.signal,
      headers: body ? { 'Content-Type': 'application/json' } : undefined,
      body: body ? JSON.stringify(body) : undefined,
    });

    if (response.status === 401 || response.status === 403) {
      throw new Error('Your session was not accepted. Sign in again and retry.');
    }
    if (response.status === 404) {
      // A missing media or review on lookup just means there is nothing to show.
      if (method === 'GET') return null as T;
      throw new Error('Add this title to My Library before rating or reviewing it.');
    }
    if (!response.ok) {
      const problem: { detail?: string; message?: string } | null = await response.json().catch(() => null);
      if (method === 'GET'){
        throw new Error('Could not load your reviews for this title. Please try again.');
      }
      else{
        throw new Error('Could not update your review. Please try again.');
      }
    }

    if (method === 'DELETE' || response.status === 204) return undefined as T;

    return await response.json();
  } catch (error) {
    if (controller.signal.aborted) {
      throw new Error('The request timed out. Try again.');
    }
    if (error instanceof TypeError) {
      throw new Error('Cannot reach the backend. Check your connection and try again.');
    }
    throw error;
  } finally {
    clearTimeout(timeout);
  }
}

function reviewPath(type: LibraryMediaType, id: string) {
  return `${REVIEWS_PATH}/${type}/${encodeURIComponent(id)}`;
}

export async function getReview(type: LibraryMediaType, id: string) {
  return (await requestReview<MediaReview | null>(reviewPath(type, id), 'GET')) ?? null;
}

export function saveReview(type: LibraryMediaType, id: string, input: MediaReview) {
  return requestReview<MediaReview>(reviewPath(type, id), 'POST', input);
}

export function deleteReview(type: LibraryMediaType, id: string) {
  return requestReview<void>(reviewPath(type, id), 'DELETE');
}
