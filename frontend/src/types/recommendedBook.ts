export type RecommendedBook = {
    googleBooksId: string;
    title: string;
    posterUrl: string | null;
    publishedDate: string | null;
    finalScore: number;
    contentScore: number | null;
    popularityScore: number;
    ratingQualityScore: number;
};