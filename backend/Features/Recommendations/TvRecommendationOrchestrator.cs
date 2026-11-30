using System.Security.Cryptography;
using System.Text;
using Backend.Constants;
using Backend.Providers;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.Tmdb;
using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;
using Palette.Api.MachineLearning.ImplicitFeedback;

namespace Backend.Features.Recommendations;

public sealed record RecommendedTv(
    int TmdbTvId,
    string Title,
    string? PosterPath,
    string? FirstAirDate,
    float FinalScore,
    float? ContentScore,
    float PopularityScore,
    float RatingQualityScore
);

public sealed class TvRecommendationOrchestrator
{
    private readonly UserInteractionService _interactions;
    private readonly MediaMetadataService _metadata;
    private readonly TvCandidateDiscoveryService _discovery;
    private readonly TvCandidateFilterService _filter;
    private readonly TmdbClient _tmdb;
    private readonly ReviewStatisticsService _reviews;

    public TvRecommendationOrchestrator(
        UserInteractionService interactions,
        MediaMetadataService metadata,
        TvCandidateDiscoveryService discovery,
        TvCandidateFilterService filter,
        TmdbClient tmdb,
        ReviewStatisticsService reviews)
    {
        _interactions = interactions;
        _metadata = metadata;
        _discovery = discovery;
        _filter = filter;
        _tmdb = tmdb;
        _reviews = reviews;
    }

    public async Task<IReadOnlyList<RecommendedTv>> RecommendTvAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid user ID.",
                nameof(userId));
        }

        if (limit < 1 || limit > 50)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit));
        }

        Console.WriteLine(
            "[TV Recommendations] Starting recommendation request.");

        // STEP 1: Retrieve user interactions.
        var interactions = await _interactions.GetInteractionsAsync(
            userId,
            cancellationToken);

        var mediaIds = interactions
            .OrderByDescending(i => i.OccurredAt)
            .ThenBy(i => i.MediaId)
            .Select(i => i.MediaId)
            .Distinct()
            .ToArray();

        // STEP 2: Retrieve metadata for interacted media.
        var features = await _metadata.GetMediaFeaturesAsync(
            mediaIds,
            cancellationToken);

        // Only TV features contribute to the TV preference profile.
        var featureLookup = features
            .Where(feature => feature.MediaType == "tv")
            .ToDictionary(feature => feature.MediaId);

        var tvInteractions = interactions
            .Where(interaction =>
                featureLookup.ContainsKey(interaction.MediaId))
            .ToArray();

        Console.WriteLine(
            $"[TV Recommendations] TV interactions: {tvInteractions.Length}");

        // STEP 3: Calculate interaction weights.
        var interactionScorer = new InteractionScorer();

        var weightedInteractions =
            interactionScorer.BuildWeightedInteractions(
                userId,
                tvInteractions,
                featureLookup)
            .ToList();

        // Include recent TV search selections.
        var selections =
            await _interactions.GetRecentTvSelectionsAsync(
                userId,
                cancellationToken);

        foreach (var (tvId, occurredAt) in selections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var details = await GetTvDetailsAsync(
                tvId,
                cancellationToken);

            if (details is not null)
            {
                weightedInteractions.Add(
                    new WeightedMediaInteraction(
                        ToFeatures(tvId, details),
                        interactionScorer.GetWeight(
                            InteractionType.SearchSelection,
                            occurredAt)));
            }
        }

        Console.WriteLine(
            $"[TV Recommendations] Weighted interactions: {weightedInteractions.Count}");

        // STEP 4: Build the TV preference profile.
        var profile = UserProfileBuilder.Build(
            userId,
            weightedInteractions);

        var preferredGenres = profile.GenrePreferences
            .Where(genre => genre.Value > 0)
            .OrderByDescending(genre => genre.Value)
            .Select(genre => genre.Key)
            .Take(3)
            .ToArray();

        Console.WriteLine(
            $"[TV Recommendations] Preferred genres: " +
            $"{string.Join(", ", preferredGenres)}");

        // STEP 5: Discover and filter candidates.
        IReadOnlyList<TmdbTvSummary> selected = [];

        if (preferredGenres.Length > 0)
        {
            var discovered = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _discovery.DiscoverAsync(
                    preferredGenres,
                    cancellationToken: cancellationToken),
                cancellationToken);

            selected = await _filter.FilterInteractedAsync(
                userId,
                discovered,
                cancellationToken);
        }

        // Fall back to general TV recommendations.
        if (selected.Count == 0)
        {
            selected = await GetGeneralCandidatesAsync(
                userId,
                cancellationToken);
        }

        if (selected.Count == 0)
        {
            return [];
        }

        Console.WriteLine(
            $"[TV Recommendations] Selected candidates: {selected.Count}");

        // STEP 6: Retrieve local review statistics.
        var localReviews = await _reviews.GetTvStatisticsAsync(
            selected.Select(tv => tv.Id).ToArray(),
            cancellationToken);

        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredNumberOfSeasons.HasValue ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0) ||
            profile.DirectorPreferences.Values.Any(weight => weight > 0) ||
            profile.StudioPreferences.Values.Any(weight => weight > 0);

        var candidates = new List<RecommendationCandidate>();

        var candidateLookup =
            new Dictionary<Guid, TmdbTvSummary>();

        var detailsLookup =
            new Dictionary<int, TmdbRecommendationTv?>();

        foreach (var tv in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // TV details provide both content features and ratings.
            var details = await GetTvDetailsAsync(
                tv.Id,
                cancellationToken);

            detailsLookup[tv.Id] = details;

            var featuresForTv = needsDetails && details is not null
                ? ToFeatures(tv.Id, details)
                : new MediaFeatures(
                    CreateCandidateId(tv.Id),
                    "tv",
                    [],
                    [],
                    [],
                    [],
                    []);

            var count = details?.VoteCount ?? 0;

            var rating = ConvertTmdbRating(
                details?.VoteAverage);

            var externalCount =
                count > 0 && rating.HasValue
                    ? count
                    : 0;

            localReviews.TryGetValue(
                tv.Id,
                out var local);

            long totalCount =
                (long)local.Count + externalCount;

            double ratingSum =
                local.RatingSum +
                (double)externalCount *
                rating.GetValueOrDefault();

            candidates.Add(
                new RecommendationCandidate(
                    featuresForTv,
                    (int)Math.Min(totalCount, int.MaxValue),
                    totalCount == 0
                        ? null
                        : (float)(ratingSum / totalCount)));

            candidateLookup.Add(
                featuresForTv.MediaId,
                tv);
        }

        // STEP 7: Calculate population scoring statistics.
        int maxReviewCount = candidates.Max(
            candidate => candidate.ReviewCount);

        var ratedCandidates = candidates
            .Where(candidate =>
                candidate.ReviewCount > 0 &&
                candidate.AverageRating.HasValue)
            .ToArray();

        float globalAverageRating = 3f;

        if (ratedCandidates.Length > 0)
        {
            double totalVotes = ratedCandidates.Sum(
                candidate => (double)candidate.ReviewCount);

            double weightedRatingSum = ratedCandidates.Sum(
                candidate =>
                    (double)candidate.ReviewCount *
                    candidate.AverageRating!.Value);

            globalAverageRating = Math.Clamp(
                (float)(weightedRatingSum / totalVotes),
                1f,
                5f);
        }

        Console.WriteLine(
            $"[TV Recommendations] Maximum vote count: {maxReviewCount}");

        Console.WriteLine(
            $"[TV Recommendations] Global average rating: {globalAverageRating:F2}");

        // STEP 8: Run the existing hybrid recommendation engine.
        var context = new RecommendationContext(
            Profile: profile,
            ExcludedMediaIds: new HashSet<Guid>(),
            MaxReviewCount: maxReviewCount,
            GlobalAverageRating: globalAverageRating);

        var engine = new HybridRecommendationEngine();

        var ranked = engine.Recommend(
            context,
            candidates,
            Math.Min(limit, candidates.Count));

        // STEP 9: Convert ranked candidates into API responses.
        var recommendations = ranked.Select(result =>
        {
            var tv = candidateLookup[result.MediaId];

            detailsLookup.TryGetValue(
                tv.Id,
                out var details);

            return new RecommendedTv(
                TmdbTvId: tv.Id,
                Title: details?.Name ?? tv.Name ?? "Unknown title",
                PosterPath: details?.PosterPath ?? tv.PosterPath,
                FirstAirDate: details?.FirstAirDate ?? tv.FirstAirDate,
                FinalScore: result.FinalScore,
                ContentScore: result.ContentScore,
                PopularityScore: result.PopularityScore,
                RatingQualityScore: result.RatingQualityScore);
        }).ToArray();

        foreach (var recommendation in recommendations.Take(5))
        {
            Console.WriteLine(
                $"[TV Recommendations] {recommendation.Title} | " +
                $"Final: {recommendation.FinalScore:F3} | " +
                $"Content: {recommendation.ContentScore?.ToString("F3") ?? "N/A"} | " +
                $"Popularity: {recommendation.PopularityScore:F3} | " +
                $"Quality: {recommendation.RatingQualityScore:F3}");
        }

        Console.WriteLine(
            $"[TV Recommendations] Returning {recommendations.Length} TV shows.");

        return recommendations;
    }

    // Retrieves popular TV shows for users without preferences.
    private async Task<IReadOnlyList<TmdbTvSummary>>
        GetGeneralCandidatesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var results = new Dictionary<int, TmdbTvSummary>();

        for (int page = 1; page <= 5; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var response = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _tmdb.DiscoverPopularTvAsync(
                    page,
                    cancellationToken),
                cancellationToken);

            foreach (var tv in response.Results)
            {
                if (tv.Id > 0)
                {
                    results.TryAdd(tv.Id, tv);
                }
            }

            if (page >= response.TotalPages ||
                response.Results.Count == 0)
            {
                break;
            }
        }

        return await _filter.FilterInteractedAsync(
            userId,
            results.Values,
            cancellationToken);
    }

    // Converts TMDB ratings from 0-10 to 1-5.
    private static float? ConvertTmdbRating(float? rating)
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

    private Task<TmdbRecommendationTv?> GetTvDetailsAsync(
        int tvId,
        CancellationToken cancellationToken)
    {
        return _metadata.GetTvDetailsAsync(
            tvId,
            cancellationToken);
    }

    private static MediaFeatures ToFeatures(
        int tvId,
        TmdbRecommendationTv details)
    {
        return RecommendationContentMapper.Tv(
            CreateCandidateId(tvId),
            details);
    }

    // Generates a stable ID unique to the TV provider and media type.
    private static Guid CreateCandidateId(int tmdbId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"tmdb:tv:{tmdbId}"));

        return new Guid(
            bytes.AsSpan(0, 16));
    }
}