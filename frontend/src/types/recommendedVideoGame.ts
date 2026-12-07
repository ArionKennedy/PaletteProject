export type RecommendedVideoGame = {
  igdbVideoGameId: number;
  title: string;
  coverImageUrl: string | null;
  releaseDate: string | null;
  finalScore: number;
  contentScore: number | null;
  popularityScore: number;
  ratingQualityScore: number;
};
