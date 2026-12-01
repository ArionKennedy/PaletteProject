
using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;

namespace Backend.Features.Recommendations.Data;

public static class RecommendationRankingService
{
    // Converts TMDB ratings from 0-10 to the 1-5 scale
    // expected by the recommendation engine.
    public static float? ConvertTmdbRating(float? rating)
    {
        if (!rating.HasValue ||
            !float.IsFinite(rating.Value) ||
            rating.Value <= 0f ||
            rating.Value > 10f)
        {
            return null;
        }

        return Math.Max(
            1f,
            rating.Value / 2f);
    }

    // Combines local Palette reviews with external provider
    // ratings to construct a recommendation candidate.
    public static RecommendationCandidate CreateCandidate(
        MediaFeatures features,
        int localReviewCount,
        long localRatingSum,
        int externalReviewCount,
        float? externalAverageRating)
    {
        var externalCount =
            externalReviewCount > 0 &&
            externalAverageRating.HasValue
                ? externalReviewCount
                : 0;

        long totalCount =
            (long)localReviewCount + externalCount;

        double ratingSum =
            localRatingSum +
            (double)externalCount *
            externalAverageRating.GetValueOrDefault();

        return new RecommendationCandidate(
            features,
            (int)Math.Min(totalCount, int.MaxValue),
            totalCount == 0
                ? null
                : (float)(ratingSum / totalCount));
    }

    // Retrieves the largest review count in the candidate set.
    public static int GetMaxReviewCount(
        IReadOnlyList<RecommendationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        return candidates.Count == 0
            ? 0
            : candidates.Max(
                candidate => candidate.ReviewCount);
    }

    // Calculates the weighted average rating across candidates.
    public static float GetGlobalAverageRating(
        IReadOnlyList<RecommendationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var ratedCandidates = candidates
            .Where(candidate =>
                candidate.ReviewCount > 0 &&
                candidate.AverageRating.HasValue)
            .ToArray();

        // Neutral prior when no rating information exists.
        if (ratedCandidates.Length == 0)
        {
            return 3f;
        }

        double totalVotes = ratedCandidates.Sum(
            candidate => (double)candidate.ReviewCount);

        double weightedRatingSum = ratedCandidates.Sum(
            candidate =>
                (double)candidate.ReviewCount *
                candidate.AverageRating!.Value);

        return Math.Clamp(
            (float)(weightedRatingSum / totalVotes),
            1f,
            5f);
    }

    // Constructs the context required by the hybrid engine.
    public static RecommendationContext CreateContext(
        UserPreferenceProfile profile,
        IReadOnlyList<RecommendationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(candidates);

        return new RecommendationContext(
            Profile: profile,
            ExcludedMediaIds: new HashSet<Guid>(),
            MaxReviewCount: GetMaxReviewCount(candidates),
            GlobalAverageRating: GetGlobalAverageRating(candidates));
    }

    // Executes the existing hybrid recommendation engine.
    public static IReadOnlyList<RecommendationResult> Rank(
        RecommendationContext context,
        IReadOnlyList<RecommendationCandidate> candidates,
        int limit)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(candidates);

        if (limit < 1 || limit > 50)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit));
        }

        if (candidates.Count == 0)
        {
            return [];
        }

        var engine = new HybridRecommendationEngine();

        return engine.Recommend(
            context,
            candidates,
            Math.Min(limit, candidates.Count));
    }
}