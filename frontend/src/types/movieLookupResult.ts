import type { MediaLookupResult } from '@/types/mediaLookupResult';

export type MovieLookupResult = MediaLookupResult & {
  runtime: number | null;
};
