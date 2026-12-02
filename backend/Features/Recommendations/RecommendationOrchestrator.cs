using Backend.Constants;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.Tmdb;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations;

public sealed record RecommendedMovie(
    int TmdbMovieId,
    string Title,
    string? PosterPath,
    string? ReleaseDate,
    float FinalScore,
    float? ContentScore,
    float PopularityScore,
    float RatingQualityScore
);

public sealed class RecommendationOrchestrator(
    RecommendationProfileService profiles,
    MediaMetadataService metadata,
    TmdbCandidateDiscoveryService discovery,
    RecommendationCandidateFilterService filter,
    ReviewStatisticsService reviews)
{
    public async Task<IReadOnlyList<RecommendedMovie>> RecommendMoviesAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await profiles.BuildMovieProfileAsync(
            userId, cancellationToken);

        var preferredGenres =
            RecommendationCandidateSelectionService.GetPreferredGenres(profile);

        var selected =
            await RecommendationCandidateSelectionService
                .SelectAsync<TmdbMovieSummary>(
                    userId,
                    TmdbConstants.PROVIDER_NAME,
                    preferredGenres.Length > 0,
                    token => discovery.DiscoverMoviesAsync(
                        preferredGenres, cancellationToken: token),
                    discovery.DiscoverGeneralMoviesAsync,
                    filter.FilterMoviesAsync,
                    cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await reviews.GetMovieStatisticsAsync(
            selected.Select(movie => movie.Id).ToArray(),
            cancellationToken);

        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredRuntimeMinutes.HasValue ||
            RecommendationCandidateSelectionService
                .HasCommonContentPreferences(profile);

        return await RecommendationRankingService.RankCandidatesAsync(
            profile,
            selected,
            async (movie, token) =>
            {
                // Optional metadata failures must not prevent
                // the remaining candidates from being ranked.
                var details = needsDetails
                    ? await metadata.TryGetMovieDetailsAsync(movie.Id, token)
                    : null;

                var candidateId = RecommendationCandidateId.Movie(movie.Id);

                var features = details is not null
                    ? RecommendationContentMapper.Movie(candidateId, details)
                    : new MediaFeatures(
                        candidateId, "movie", [], [], [], [], []);

                var (count, rating) =
                    RecommendationRankingService.ResolveTmdbRating(
                        details?.VoteCount ?? 0,
                        details?.VoteAverage,
                        movie.VoteCount,
                        movie.VoteAverage);

                localReviews.TryGetValue(movie.Id, out var local);

                return RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    count,
                    rating);
            },
            (movie, result) => new RecommendedMovie(
                movie.Id,
                movie.Title,
                movie.PosterPath,
                movie.ReleaseDate,
                result.FinalScore,
                result.ContentScore,
                result.PopularityScore,
                result.RatingQualityScore),
            limit,
            cancellationToken);
    }
}