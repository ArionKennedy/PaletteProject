import type { MediaLookupResult } from '@/types/mediaLookupResult';

export type TvLookupResult = MediaLookupResult & {
  numberOfSeasons: number | null;
};