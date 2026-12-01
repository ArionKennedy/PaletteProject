using System.Security.Cryptography;
using System.Text;
using Backend.Constants;
using Backend.Providers;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.Tmdb;
using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;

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
    private readonly RecommendationProfileService _profiles;
    private readonly MediaMetadataService _metadata;
    private readonly TvCandidateDiscoveryService _discovery;
    private readonly TvCandidateFilterService _filter;
    private readonly TmdbClient _tmdb;
    private readonly ReviewStatisticsService _reviews;

    public TvRecommendationOrchestrator(
        RecommendationProfileService profiles,
        MediaMetadataService metadata,
        TvCandidateDiscoveryService discovery,
        TvCandidateFilterService filter,
        TmdbClient tmdb,
        ReviewStatisticsService reviews)
    {
        _profiles = profiles;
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
            throw new ArgumentException("Invalid user ID.", nameof(userId));

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));

        var profile = await _profiles.BuildTvProfileAsync(
            userId, cancellationToken);

        var preferredGenres = profile.GenrePreferences
            .Where(genre => genre.Value > 0)
            .OrderByDescending(genre => genre.Value)
            .Select(genre => genre.Key)
            .Take(3)
            .ToArray();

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
                userId, discovered, cancellationToken);
        }

        if (selected.Count == 0)
            selected = await GetGeneralCandidatesAsync(
                userId, cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await _reviews.GetTvStatisticsAsync(
            selected.Select(tv => tv.Id).ToArray(),
            cancellationToken);

        // Determine whether detailed content metadata is needed.
        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredNumberOfSeasons.HasValue ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0) ||
            profile.DirectorPreferences.Values.Any(weight => weight > 0) ||
            profile.StudioPreferences.Values.Any(weight => weight > 0);

        var candidates = new List<RecommendationCandidate>();
        var candidateLookup = new Dictionary<Guid, TmdbTvSummary>();
        var detailsLookup = new Dictionary<int, TmdbRecommendationTv?>();

        foreach (var tv in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var summaryRating =
                RecommendationRankingService.ConvertTmdbRating(
                    tv.VoteAverage);

            var hasSummaryRatings =
                tv.VoteCount > 0 && summaryRating.HasValue;

            // Only retrieve details when necessary.
            var details = needsDetails || !hasSummaryRatings
                ? await _metadata.GetTvDetailsAsync(
                    tv.Id, cancellationToken)
                : null;

            detailsLookup[tv.Id] = details;

            var features = needsDetails && details is not null
                ? ToFeatures(tv.Id, details)
                : new MediaFeatures(
                    CreateCandidateId(tv.Id),
                    "tv", [], [], [], [], []);

            // Prefer detailed ratings, falling back to summary ratings.
            var count = details?.VoteCount ?? 0;
            var rating = RecommendationRankingService.ConvertTmdbRating(
                details?.VoteAverage);

            if (count <= 0 || rating is null)
            {
                count = tv.VoteCount;
                rating = summaryRating;
            }

            localReviews.TryGetValue(tv.Id, out var local);

            candidates.Add(
                RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    count,
                    rating));

            candidateLookup.Add(features.MediaId, tv);
        }

        var context = RecommendationRankingService.CreateContext(
            profile, candidates);

        var ranked = RecommendationRankingService.Rank(
            context, candidates, limit);

        return ranked.Select(result =>
        {
            var tv = candidateLookup[result.MediaId];

            detailsLookup.TryGetValue(tv.Id, out var details);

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
    }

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
                    page, cancellationToken),
                cancellationToken);

            foreach (var tv in response.Results)
            {
                if (tv.Id > 0)
                    results.TryAdd(tv.Id, tv);
            }

            if (page >= response.TotalPages ||
                response.Results.Count == 0)
                break;
        }

        return await _filter.FilterInteractedAsync(
            userId, results.Values, cancellationToken);
    }

    private static MediaFeatures ToFeatures(
        int tvId,
        TmdbRecommendationTv details)
    {
        return RecommendationContentMapper.Tv(
            CreateCandidateId(tvId), details);
    }

    private static Guid CreateCandidateId(int tmdbId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"tmdb:tv:{tmdbId}"));

        return new Guid(bytes.AsSpan(0, 16));
    }
}