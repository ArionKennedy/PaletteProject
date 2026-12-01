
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

public sealed class RecommendationOrchestrator
{
    private readonly RecommendationProfileService _profiles;
    private readonly MediaMetadataService _metadata;
    private readonly TmdbCandidateDiscoveryService _discovery;
    private readonly RecommendationCandidateFilterService _filter;
    private readonly ReviewStatisticsService _reviews;

    public RecommendationOrchestrator(
        RecommendationProfileService profiles,
        MediaMetadataService metadata,
        TmdbCandidateDiscoveryService discovery,
        RecommendationCandidateFilterService filter,
        ReviewStatisticsService reviews)
    {
        _profiles = profiles;
        _metadata = metadata;
        _discovery = discovery;
        _filter = filter;
        _reviews = reviews;
    }

    public async Task<IReadOnlyList<RecommendedMovie>> RecommendMoviesAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await _profiles.BuildMovieProfileAsync(
            userId, cancellationToken);

        var preferredGenres =
            RecommendationCandidateSelectionService.GetPreferredGenres(profile);

        var selected =
            await RecommendationCandidateSelectionService
                .SelectAsync<TmdbMovieSummary>(
                    userId,
                    TmdbConstants.PROVIDER_NAME,
                    preferredGenres.Length > 0,
                    token => _discovery.DiscoverMoviesAsync(
                        preferredGenres, cancellationToken: token),
                    _discovery.DiscoverGeneralMoviesAsync,
                    _filter.FilterMoviesAsync,
                    cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await _reviews.GetMovieStatisticsAsync(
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
                var details = needsDetails
                    ? await _metadata.GetMovieDetailsAsync(movie.Id, token)
                    : null;

                var candidateId = RecommendationCandidateId.Movie(movie.Id);

                var features = details is not null
                    ? RecommendationContentMapper.Movie(candidateId, details)
                    : new MediaFeatures(
                        candidateId, "movie", [], [], [], [], []);

                var count = details?.VoteCount ?? 0;
                var rating = RecommendationRankingService.ConvertTmdbRating(
                    details?.VoteAverage);

                if (count <= 0 || rating is null)
                {
                    count = movie.VoteCount;
                    rating = RecommendationRankingService.ConvertTmdbRating(
                        movie.VoteAverage);
                }

                localReviews.TryGetValue(movie.Id, out var local);

                return RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    count,
                    rating);
            },
            (movie, result) => new RecommendedMovie(
                TmdbMovieId: movie.Id,
                Title: movie.Title,
                PosterPath: movie.PosterPath,
                ReleaseDate: movie.ReleaseDate,
                FinalScore: result.FinalScore,
                ContentScore: result.ContentScore,
                PopularityScore: result.PopularityScore,
                RatingQualityScore: result.RatingQualityScore),
            limit,
            cancellationToken);
    }
}