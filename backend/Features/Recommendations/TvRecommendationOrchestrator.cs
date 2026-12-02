using Backend.Constants;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.Tmdb;
using Palette.Api.MachineLearning.ContentBased;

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

public sealed class TvRecommendationOrchestrator(
    RecommendationProfileService profiles,
    MediaMetadataService metadata,
    TmdbCandidateDiscoveryService discovery,
    RecommendationCandidateFilterService filter,
    ReviewStatisticsService reviews)
{
    public async Task<IReadOnlyList<RecommendedTv>> RecommendTvAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await profiles.BuildTvProfileAsync(
            userId, cancellationToken);

        var preferredGenres =
            RecommendationCandidateSelectionService.GetPreferredGenres(profile);

        var selected =
            await RecommendationCandidateSelectionService
                .SelectAsync<TmdbTvSummary>(
                    userId,
                    TmdbConstants.PROVIDER_NAME,
                    preferredGenres.Length > 0,
                    token => discovery.DiscoverTvAsync(
                        preferredGenres, cancellationToken: token),
                    discovery.DiscoverGeneralTvAsync,
                    filter.FilterTvAsync,
                    cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await reviews.GetTvStatisticsAsync(
            selected.Select(tv => tv.Id).ToArray(),
            cancellationToken);

        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredNumberOfSeasons.HasValue ||
            RecommendationCandidateSelectionService
                .HasCommonContentPreferences(profile);

        var detailsLookup =
            new Dictionary<int, TmdbRecommendationTv?>();

        return await RecommendationRankingService.RankCandidatesAsync(
            profile,
            selected,
            async (tv, token) =>
            {
                var summaryRating =
                    RecommendationRankingService.ConvertTmdbRating(
                        tv.VoteAverage);

                var hasSummaryRatings =
                    tv.VoteCount > 0 && summaryRating.HasValue;

                // Optional metadata failures must not prevent
                // the remaining candidates from being ranked.
                var details = needsDetails || !hasSummaryRatings
                    ? await metadata.TryGetTvDetailsAsync(tv.Id, token)
                    : null;

                detailsLookup[tv.Id] = details;

                var candidateId = RecommendationCandidateId.Tv(tv.Id);

                var features = needsDetails && details is not null
                    ? RecommendationContentMapper.Tv(candidateId, details)
                    : new MediaFeatures(
                        candidateId, "tv", [], [], [], [], []);

                var (count, rating) =
                    RecommendationRankingService.ResolveTmdbRating(
                        details?.VoteCount ?? 0,
                        details?.VoteAverage,
                        tv.VoteCount,
                        tv.VoteAverage);

                localReviews.TryGetValue(tv.Id, out var local);

                return RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    count,
                    rating);
            },
            (tv, result) =>
            {
                detailsLookup.TryGetValue(tv.Id, out var details);

                return new RecommendedTv(
                    tv.Id,
                    details?.Name ?? tv.Name ?? "Unknown title",
                    details?.PosterPath ?? tv.PosterPath,
                    details?.FirstAirDate ?? tv.FirstAirDate,
                    result.FinalScore,
                    result.ContentScore,
                    result.PopularityScore,
                    result.RatingQualityScore);
            },
            limit,
            cancellationToken);
    }
}