using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;

namespace Backend.Features.Recommendations.Data;

public static class RecommendationRankingService
{
    public static void ValidateRequest(Guid userId, int limit)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Invalid user ID.", nameof(userId));

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));
    }

    public static float? ConvertTmdbRating(float? rating)
    {
        if (!rating.HasValue ||
            !float.IsFinite(rating.Value) ||
            rating.Value <= 0f ||
            rating.Value > 10f)
        {
            return null;
        }

        return Math.Max(1f, rating.Value / 2f);
    }

    public static (int Count, float? Rating) ResolveTmdbRating(
        int detailCount,
        float? detailRating,
        int summaryCount,
        float? summaryRating)
    {
        var rating = ConvertTmdbRating(detailRating);

        return detailCount > 0 && rating.HasValue
            ? (detailCount, rating)
            : (summaryCount, ConvertTmdbRating(summaryRating));
    }

    public static RecommendationCandidate CreateCandidate(
        MediaFeatures features,
        int localReviewCount,
        long localRatingSum,
        int externalReviewCount,
        float? externalAverageRating)
    {
        var externalCount =
            externalReviewCount > 0 && externalAverageRating.HasValue
                ? externalReviewCount
                : 0;

        long totalCount = (long)localReviewCount + externalCount;

        double ratingSum = localRatingSum +
            (double)externalCount *
            externalAverageRating.GetValueOrDefault();

        return new RecommendationCandidate(
            features,
            (int)Math.Min(totalCount, int.MaxValue),
            totalCount == 0
                ? null
                : (float)(ratingSum / totalCount));
    }

    public static int GetMaxReviewCount(
        IReadOnlyList<RecommendationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        return candidates.Count == 0
            ? 0
            : candidates.Max(candidate => candidate.ReviewCount);
    }

    public static float GetGlobalAverageRating(
        IReadOnlyList<RecommendationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var ratedCandidates = candidates
            .Where(candidate =>
                candidate.ReviewCount > 0 &&
                candidate.AverageRating.HasValue)
            .ToArray();

        if (ratedCandidates.Length == 0)
            return 3f;

        double totalVotes = ratedCandidates.Sum(
            candidate => (double)candidate.ReviewCount);

        double weightedRatingSum = ratedCandidates.Sum(
            candidate => (double)candidate.ReviewCount *
                candidate.AverageRating!.Value);

        return Math.Clamp(
            (float)(weightedRatingSum / totalVotes),
            1f, 5f);
    }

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

    public static IReadOnlyList<RecommendationResult> Rank(
        RecommendationContext context,
        IReadOnlyList<RecommendationCandidate> candidates,
        int limit)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(candidates);

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));

        if (candidates.Count == 0)
            return [];

        var engine = new HybridRecommendationEngine();

        return engine.Recommend(
            context,
            candidates,
            Math.Min(limit, candidates.Count));
    }

    public static async Task<IReadOnlyList<TResult>>
        RankCandidatesAsync<TSource, TResult>(
            UserPreferenceProfile profile,
            IReadOnlyList<TSource> sources,
            Func<TSource, CancellationToken,
                Task<RecommendationCandidate>> buildCandidate,
            Func<TSource, RecommendationResult, TResult> mapResult,
            int limit,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(buildCandidate);
        ArgumentNullException.ThrowIfNull(mapResult);

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));

        if (sources.Count == 0)
            return [];

        var candidates =
            new List<RecommendationCandidate>(sources.Count);

        var lookup = new Dictionary<Guid, TSource>(sources.Count);

        foreach (var source in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidate = await buildCandidate(
                source, cancellationToken);

            candidates.Add(candidate);
            lookup.Add(candidate.Media.MediaId, source);
        }

        var context = CreateContext(profile, candidates);
        var ranked = Rank(context, candidates, limit);

        return ranked
            .Select(result => mapResult(
                lookup[result.MediaId], result))
            .ToArray();
    }
}