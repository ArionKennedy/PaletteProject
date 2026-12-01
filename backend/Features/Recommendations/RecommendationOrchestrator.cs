
using Backend.Constants;
using Backend.Providers;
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
    private readonly MovieCandidateDiscoveryService _discovery;
    private readonly RecommendationCandidateFilterService _filter;
    private readonly TmdbClient _tmdb;
    private readonly ReviewStatisticsService _reviews;

    public RecommendationOrchestrator(
        RecommendationProfileService profiles,
        MediaMetadataService metadata,
        MovieCandidateDiscoveryService discovery,
        RecommendationCandidateFilterService filter,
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

    public async Task<IReadOnlyList<RecommendedMovie>> RecommendMoviesAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await _profiles.BuildMovieProfileAsync(
            userId, cancellationToken);

        var preferredGenres = profile.GenrePreferences
            .Where(genre => genre.Value > 0)
            .OrderByDescending(genre => genre.Value)
            .Select(genre => genre.Key)
            .Take(3)
            .ToArray();

        IReadOnlyList<TmdbMovieSummary> selected = [];

        if (preferredGenres.Length > 0)
        {
            var discovered = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _discovery.DiscoverAsync(
                    preferredGenres,
                    cancellationToken: cancellationToken),
                cancellationToken);

            selected = await _filter.FilterMoviesAsync(
                userId, discovered, cancellationToken);
        }

        if (selected.Count == 0)
            selected = await GetGeneralCandidatesAsync(
                userId, cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await _reviews.GetMovieStatisticsAsync(
            selected.Select(movie => movie.Id).ToArray(),
            cancellationToken);

        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredRuntimeMinutes.HasValue ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0) ||
            profile.DirectorPreferences.Values.Any(weight => weight > 0) ||
            profile.StudioPreferences.Values.Any(weight => weight > 0);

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

    private async Task<IReadOnlyList<TmdbMovieSummary>>
        GetGeneralCandidatesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var results = new Dictionary<int, TmdbMovieSummary>();

        for (int page = 1; page <= 5; page++)
        {
            var response = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _tmdb.DiscoverPopularMoviesAsync(
                    page, cancellationToken),
                cancellationToken);

            foreach (var movie in response.Results)
            {
                if (movie.Id > 0)
                    results.TryAdd(movie.Id, movie);
            }

            if (page >= response.TotalPages ||
                response.Results.Count == 0)
                break;
        }

        return await _filter.FilterMoviesAsync(
            userId, results.Values, cancellationToken);
    }
}