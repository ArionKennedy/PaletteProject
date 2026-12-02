export type RecommendedTv = {
  tmdbTvId: number;
  title: string;
  posterPath: string | null;
  firstAirDate: string | null;
  finalScore: number;
  contentScore: number | null;
  popularityScore: number;
  ratingQualityScore: number;
};