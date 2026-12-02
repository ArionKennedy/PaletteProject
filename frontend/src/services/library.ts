import { LIBRARY_MESSAGES, LOGGING_REQUEST_TIMEOUT_MS } from '@/constants/logging';
import { fetchWithAuth } from '@/services/api';
import type { LibraryCounts, LibraryMediaType, LibraryPage, LibraryPreviews, LibrarySavedStatus, LibraryMembership } from '@/types/library';

const LIBRARY_PATH = '/api/me/library';

async function requestLibrary<T>(path: string, method: 'GET' | 'PUT' | 'DELETE' = 'GET'): Promise<T> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), LOGGING_REQUEST_TIMEOUT_MS);
  const failureMessage = method === 'GET'
    ? LIBRARY_MESSAGES.loadFailed
    : LIBRARY_MESSAGES.updateFailedRetry;
  let response: Response;
  try {
    response = await fetchWithAuth(path, { method, signal: controller.signal });
    if (response.ok) return await response.json();
  } catch (error) {
    if (__DEV__) console.warn('Library request failed', error);
    if (controller.signal.aborted) {
      throw new Error(LIBRARY_MESSAGES.timedOut);
    }
    throw new Error(failureMessage);
  } finally {
    clearTimeout(timeout);
  }
  if (__DEV__) console.warn('Library request returned HTTP', response.status);
  if (response.status === 401 || response.status === 403) {
    throw new Error(LIBRARY_MESSAGES.signInRequired);
  }
  throw new Error(failureMessage);
}

export function getLibraryCounts() {
  return requestLibrary<LibraryCounts>(LIBRARY_PATH);
}

export function getLibraryCounts() {
  return requestLibrary<LibraryCounts>(LIBRARY_PATH);
}

export function getLibraryPreviews() {
  return requestLibrary<LibraryPreviews>(`${LIBRARY_PATH}/previews`);
}

export function getLibraryPage(type: LibraryMediaType, page = 1) {
  return requestLibrary<LibraryPage>(`${LIBRARY_PATH}/${type}?page=${page}`);
}

function itemPath(type: LibraryMediaType, id: string) {
  return `${LIBRARY_PATH}/${type}/${encodeURIComponent(id)}`;
}

export function getLibrarySavedStatus(type: LibraryMediaType, id: string) {
  return requestLibrary<LibrarySavedStatus>(itemPath(type, id));
}

export function setLibrarySavedStatus(type: LibraryMediaType, id: string, saved: boolean) {
  return requestLibrary<LibrarySavedStatus>(itemPath(type, id), saved ? 'PUT' : 'DELETE');
}
