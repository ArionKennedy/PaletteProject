export type MediaType = 'movie' | 'tv' | 'book';
export type MediaConsumptionLabel = 'Watched' | 'Read';

export const MEDIA_CONSUMPTION_LABELS: Record<MediaType, MediaConsumptionLabel> = {
  movie: 'Watched',
  tv: 'Watched',
  book: 'Read',
};

export function getMediaConsumptionLabel(mediaType: MediaType): MediaConsumptionLabel {
  return MEDIA_CONSUMPTION_LABELS[mediaType];
}

export const MEDIA_TYPE_LABELS: Record<MediaType, string> = {
  movie: 'Movie',
  tv: 'TV Show',
  book: 'Book',
};

export function getMediaTypeLabel(mediaType: MediaType): string {
  return MEDIA_TYPE_LABELS[mediaType];
}

export type MediaLookupResult = {
  externalId: string;
  saved?: boolean;
  mediaType: MediaType;
  title: string;
  releaseDate: string | null;
  posterUrl: string | null;
  description: string | null;
  savedAt?: string;
  review?: string;
  rating?: number;
};
