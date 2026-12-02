import { MediaReview } from "./review";

export type MediaType = 'movie' | 'tv' | 'book' | 'game';
export type MediaConsumptionLabel = 'Watched' | 'Read' | 'Played';
export type MediaNonConsumptionLabel = 'Not Watched' | 'Not Read' | 'Not Played';

export const MEDIA_CONSUMPTION_LABELS: Record<MediaType, MediaConsumptionLabel> = {
  movie: 'Watched',
  tv: 'Watched',
  book: 'Read',
  game: 'Played',
};

export const MEDIA_NON_CONSUMPTION_LABELS: Record<MediaType, MediaNonConsumptionLabel> = {
  movie: 'Not Watched',
  tv: 'Not Watched',
  book: 'Not Read',
  game: 'Not Played',
};

export function getMediaConsumptionLabel(mediaType: MediaType): MediaConsumptionLabel {
  return MEDIA_CONSUMPTION_LABELS[mediaType];
}

export function getMediaNonConsumptionLabel(mediaType: MediaType): MediaNonConsumptionLabel {
  return MEDIA_NON_CONSUMPTION_LABELS[mediaType];
}

export const MEDIA_TYPE_LABELS: Record<MediaType, string> = {
  movie: 'Movie',
  tv: 'TV Show',
  book: 'Book',
  game: 'Game',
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
  review?: MediaReview;
};
