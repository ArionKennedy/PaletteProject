import type { MediaLookupResult } from '@/types/mediaLookupResult';

export type BookLookupResult = MediaLookupResult & {
  isbn: string | null;
};
