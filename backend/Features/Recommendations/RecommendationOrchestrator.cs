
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
    private readonly MovieCandidateFilterService _filter;
    private readonly TmdbClient _tmdb;
    private readonly ReviewStatisticsService _reviews;

    public RecommendationOrchestrator(
        RecommendationProfileService profiles,
        MediaMetadataService metadata,
        MovieCandidateDiscoveryService discovery,
        MovieCandidateFilterService filter,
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
        if (userId == Guid.Empty)
            throw new ArgumentException("Invalid user ID.", nameof(userId));

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));

        var profile = await _profiles.BuildMovieProfileAsync(
            userId, cancellationToken);

        var preferredGenres = profile.GenrePreferences
            .Where(g => g.Value > 0)
            .OrderByDescending(g => g.Value)
            .Select(g => g.Key)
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

            selected = await _filter.FilterInteractedAsync(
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

        // Determine whether detailed content metadata is needed.
        var needsDetails =
            preferredGenres.Length > 0 ||
            profile.PreferredRuntimeMinutes.HasValue ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0) ||
            profile.DirectorPreferences.Values.Any(weight => weight > 0) ||
            profile.StudioPreferences.Values.Any(weight => weight > 0);

        var candidates = new List<RecommendationCandidate>();
        var candidateLookup = new Dictionary<Guid, TmdbMovieSummary>();

        foreach (var movie in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var details = needsDetails
                ? await _metadata.GetMovieDetailsAsync(
                    movie.Id, cancellationToken)
                : null;

            var features = details is not null
                ? ToFeatures(movie.Id, details)
                : new MediaFeatures(
                    CreateCandidateId(movie.Id),
                    "movie", [], [], [], [], []);

            // Prefer detailed ratings, falling back to summary ratings.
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

            candidates.Add(
                RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    count,
                    rating));

            candidateLookup.Add(features.MediaId, movie);
        }

        var context = RecommendationRankingService.CreateContext(
            profile, candidates);

        var ranked = RecommendationRankingService.Rank(
            context, candidates, limit);

        return ranked.Select(result =>
        {
            var movie = candidateLookup[result.MediaId];

            return new RecommendedMovie(
                TmdbMovieId: movie.Id,
                Title: movie.Title,
                PosterPath: movie.PosterPath,
                ReleaseDate: movie.ReleaseDate,
                FinalScore: result.FinalScore,
                ContentScore: result.ContentScore,
                PopularityScore: result.PopularityScore,
                RatingQualityScore: result.RatingQualityScore);
        }).ToArray();
    }

    private async Task<IReadOnlyList<TmdbMovieSummary>>
        GetGeneralCandidatesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var results = new Dictionary<int, TmdbMovieSummary>();

        // Discover candidates before applying the recommendation limit.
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

        return await _filter.FilterInteractedAsync(
            userId, results.Values, cancellationToken);
    }

    private static MediaFeatures ToFeatures(
        int movieId,
        TmdbRecommendationMovie details)
    {
        return RecommendationContentMapper.Movie(
            CreateCandidateId(movieId), details);
    }

    private static Guid CreateCandidateId(int tmdbId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"tmdb:movie:{tmdbId}"));

        return new Guid(bytes.AsSpan(0, 16));
    }
}