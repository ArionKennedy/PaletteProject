export const LOGGING_REQUEST_TIMEOUT_MS = 15000;

export const LIBRARY_MESSAGES = {
  loadFailed: 'Could not load your library. Please try again later.',
  listLoadFailed: 'Could not load this list. Please try again later',
  savedStatusCheckFailed: "Couldn’t check if this item is saved. Please try again later.",
  updateFailed: 'Could not update your library. Please try again later.',
  updateFailedRetry: 'Could not update your library. Please try again later.',
  timedOut: 'The request timed out. Please try again later.',
  signInRequired: 'Please sign in again to access your library.',
  loadingLibrary: 'Loading library',
  loadingList: 'Loading list',
  emptyCategory: 'Nothing saved yet.',
  emptyList: 'Nothing saved in this list yet.',
  unavailableList: 'This list is unavailable. Please try again later',
} as const;
