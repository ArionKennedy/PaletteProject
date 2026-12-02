import type { MediaType } from '@/types/mediaLookupResult';

export type MediaSearchResult = {
  externalId: string;
  mediaType: MediaType;
  title: string;
  releaseDate: string | null;   
  posterUrl: string | null;
};
