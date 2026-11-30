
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
    private readonly UserInteractionService _interactions;
    private readonly MediaMetadataService _metadata;
    private readonly MovieCandidateDiscoveryService _discovery;
    private readonly MovieCandidateFilterService _filter;
    private readonly TmdbClient _tmdb;
    private readonly ReviewStatisticsService _reviews;

    public RecommendationOrchestrator(
        UserInteractionService interactions,
        MediaMetadataService metadata,
        MovieCandidateDiscoveryService discovery,
        MovieCandidateFilterService filter,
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

    public async Task<IReadOnlyList<RecommendedMovie>> RecommendMoviesAsync(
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
            "[Recommendations] Starting recommendation request.");

        // STEP 1: Retrieve user interactions.
        var interactions = await _interactions.GetInteractionsAsync(
            userId,
            cancellationToken);

        Console.WriteLine(
            $"[Recommendations] User interactions: {interactions.Count}");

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

        Console.WriteLine(
            $"[Recommendations] Media features: {features.Count}");

        var featureLookup = features.ToDictionary(
            f => f.MediaId);

        // STEP 3: Calculate interaction weights.
        var interactionScorer = new InteractionScorer();

        var weightedInteractions =
            interactionScorer.BuildWeightedInteractions(
                userId,
                interactions,
                featureLookup).ToList();

        var selections = await _interactions.GetRecentMovieSelectionsAsync(userId, cancellationToken);
        foreach (var (movieId, occurredAt) in selections)
        {
            var details = await GetMovieDetailsAsync(movieId, cancellationToken);
            if (details is not null)
            {
                weightedInteractions.Add(new WeightedMediaInteraction(
                    ToFeatures(movieId, details),
                    interactionScorer.GetWeight(InteractionType.SearchSelection, occurredAt)));
            }
        }

        Console.WriteLine(
            $"[Recommendations] Weighted interactions: {weightedInteractions.Count}");

        // STEP 4: Build user preference profile.
        var profile = UserProfileBuilder.Build(
            userId,
            weightedInteractions);

        var preferredGenres = profile.GenrePreferences
            .Where(g => g.Value > 0)
            .OrderByDescending(g => g.Value)
            .Select(g => g.Key)
            .Take(3)
            .ToArray();

        Console.WriteLine(
            $"[Recommendations] Preferred genres: {string.Join(", ", preferredGenres)}");

        IReadOnlyList<TmdbMovieSummary> selected = [];
        if (preferredGenres.Length > 0)
        {
            var discovered = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _discovery.DiscoverAsync(preferredGenres, cancellationToken: cancellationToken),
                cancellationToken);
            selected = await _filter.FilterInteractedAsync(userId, discovered, cancellationToken);
        }

        if (selected.Count == 0)
            selected = await GetGeneralCandidatesAsync(userId, cancellationToken);

        if (selected.Count == 0)
            return [];

        var localReviews = await _reviews.GetMovieStatisticsAsync(
            selected.Select(movie => movie.Id).ToArray(), cancellationToken);

        // A genre-less profile can still match movie runtime, writers, directors or studios.
        var needsDetails = preferredGenres.Length > 0 || profile.PreferredRuntimeMinutes.HasValue
            || profile.AuthorPreferences.Values.Any(weight => weight > 0)
            || profile.DirectorPreferences.Values.Any(weight => weight > 0)
            || profile.StudioPreferences.Values.Any(weight => weight > 0);

        var candidates = new List<RecommendationCandidate>();
        var candidateLookup = new Dictionary<Guid, TmdbMovieSummary>();
        foreach (var movie in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var details = needsDetails ? await GetMovieDetailsAsync(movie.Id, cancellationToken) : null;
            var featuresForMovie = details is not null
                ? ToFeatures(movie.Id, details)
                : new MediaFeatures(CreateCandidateId(movie.Id), "movie", [], [], [], [], []);

            // Details and summary describe the same TMDB votes; use only one valid pair.
            var count = details?.VoteCount ?? 0;
            var rating = ConvertTmdbRating(details?.VoteAverage);
            if (count <= 0 || rating is null)
            {
                count = movie.VoteCount;
                rating = ConvertTmdbRating(movie.VoteAverage);
            }

            var externalCount = count > 0 && rating.HasValue ? count : 0;
            localReviews.TryGetValue(movie.Id, out var local);
            long totalCount = (long)local.Count + externalCount;
            double ratingSum = local.RatingSum + (double)externalCount * rating.GetValueOrDefault();

            candidates.Add(new RecommendationCandidate(featuresForMovie,
                (int)Math.Min(totalCount, int.MaxValue),
                totalCount == 0 ? null : (float)(ratingSum / totalCount)));
            candidateLookup.Add(featuresForMovie.MediaId, movie);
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

            globalAverageRating = (float)(
                weightedRatingSum / totalVotes);

            globalAverageRating = Math.Clamp(
                globalAverageRating,
                1f,
                5f);
        }

        Console.WriteLine(
            $"[Recommendations] Maximum vote count: {maxReviewCount}");

        Console.WriteLine(
            $"[Recommendations] Global average rating: {globalAverageRating:F2}");

        // STEP 8: Run the original hybrid recommendation engine.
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

        Console.WriteLine(
            $"[Recommendations] Hybrid engine results: {ranked.Count}");

        // STEP 9: Return ranked movies to Explore.
        var recommendations = ranked.Select(result =>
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

        foreach (var recommendation in recommendations.Take(5))
        {
            Console.WriteLine(
                $"[Recommendations] {recommendation.Title} | " +
                $"Final: {recommendation.FinalScore:F3} | " +
                $"Content: {recommendation.ContentScore?.ToString("F3") ?? "N/A"} | " +
                $"Popularity: {recommendation.PopularityScore:F3} | " +
                $"Quality: {recommendation.RatingQualityScore:F3}");
        }

        Console.WriteLine(
            $"[Recommendations] Returning {recommendations.Length} personalized movies.");

        return recommendations;
    }

    private async Task<IReadOnlyList<TmdbMovieSummary>> GetGeneralCandidatesAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var results = new Dictionary<int, TmdbMovieSummary>();
        // Bound discovery independently of the response limit: rank before taking top N.
        for (int page = 1; page <= 5; page++)
        {
            var response = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _tmdb.DiscoverPopularMoviesAsync(page, cancellationToken),
                cancellationToken);
            foreach (var movie in response.Results)
                if (movie.Id > 0)
                    results.TryAdd(movie.Id, movie);

            if (page >= response.TotalPages || response.Results.Count == 0)
                break;
        }

        return await _filter.FilterInteractedAsync(userId, results.Values, cancellationToken);
    }

    // Converts TMDB's 0-10 scale to the 1-5 range
    // expected by BayesianRatingScorer.
    private static float? ConvertTmdbRating(float? rating)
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

    private Task<TmdbRecommendationMovie?> GetMovieDetailsAsync(int movieId, CancellationToken cancellationToken) =>
        _metadata.GetMovieDetailsAsync(movieId, cancellationToken);

    private static MediaFeatures ToFeatures(int movieId, TmdbRecommendationMovie details) =>
        RecommendationContentMapper.Movie(CreateCandidateId(movieId), details);

    private static Guid CreateCandidateId(int tmdbId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"tmdb:movie:{tmdbId}"));

        return new Guid(bytes.AsSpan(0, 16));
    }
}
