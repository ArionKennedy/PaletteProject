using System.Security.Cryptography;
using System.Text;

using Backend.Constants;
using Backend.Providers;
using Backend.Providers.GoogleBooks;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;

using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;
using Palette.Api.MachineLearning.ImplicitFeedback;

namespace Backend.Features.Recommendations;

public sealed record RecommendedBook(
    string GoogleBooksId,
    string Title,
    string? PosterUrl,
    string? PublishedDate,
    float FinalScore,
    float? ContentScore,
    float PopularityScore,
    float RatingQualityScore
);

public sealed class BookRecommendationOrchestrator
{
    private readonly UserInteractionService _interactions;
    private readonly MediaMetadataService _metadata;
    private readonly BookCandidateDiscoveryService _discovery;
    private readonly BookCandidateFilterService _filter;
    private readonly ReviewStatisticsService _reviews;

    public BookRecommendationOrchestrator(
        UserInteractionService interactions,
        MediaMetadataService metadata,
        BookCandidateDiscoveryService discovery,
        BookCandidateFilterService filter,
        ReviewStatisticsService reviews)
    {
        _interactions = interactions;
        _metadata = metadata;
        _discovery = discovery;
        _filter = filter;
        _reviews = reviews;
    }

    public async Task<IReadOnlyList<RecommendedBook>>
        RecommendBooksAsync(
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
            "[Book Recommendations] Starting recommendation request.");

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

        // STEP 2: Retrieve metadata for interacted books.
        var features = await _metadata.GetMediaFeaturesAsync(
            mediaIds,
            cancellationToken,
            mediaType: "book");

        var featureLookup = features
            .Where(feature => feature.MediaType == "book")
            .ToDictionary(feature => feature.MediaId);

        var bookInteractions = interactions
            .Where(interaction =>
                featureLookup.ContainsKey(interaction.MediaId))
            .ToArray();

        Console.WriteLine(
            $"[Book Recommendations] Book interactions: " +
            $"{bookInteractions.Length}");

        // STEP 3: Calculate interaction weights.
        var interactionScorer = new InteractionScorer();

        var weightedInteractions =
            interactionScorer.BuildWeightedInteractions(
                userId,
                bookInteractions,
                featureLookup)
            .ToList();

        // Include recent book search selections.
        var selections =
            await _interactions.GetRecentBookSelectionsAsync(
                userId,
                cancellationToken);

        foreach (var (bookId, occurredAt) in selections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var details = await _metadata.GetBookDetailsAsync(
                bookId,
                cancellationToken);

            if (details is not null)
            {
                weightedInteractions.Add(
                    new WeightedMediaInteraction(
                        ToFeatures(details),
                        interactionScorer.GetWeight(
                            InteractionType.SearchSelection,
                            occurredAt)));
            }
        }

        Console.WriteLine(
            $"[Book Recommendations] Weighted interactions: " +
            $"{weightedInteractions.Count}");

        // STEP 4: Build the book preference profile.
        var profile = UserProfileBuilder.Build(
            userId,
            weightedInteractions);

        var hasDiscoveryPreferences =
            profile.GenrePreferences.Values.Any(
                weight => weight > 0f) ||
            profile.AuthorPreferences.Values.Any(
                weight => weight > 0f) ||
            profile.PublisherPreferences.Values.Any(
                weight => weight > 0f);

        Console.WriteLine(
            $"[Book Recommendations] Preferred genres: " +
            $"{string.Join(", ", profile.GenrePreferences.Keys)}");

        Console.WriteLine(
            $"[Book Recommendations] Preferred authors: " +
            $"{string.Join(", ", profile.AuthorPreferences.Keys)}");

        Console.WriteLine(
            $"[Book Recommendations] Preferred page count: " +
            $"{profile.PreferredPageCount?.ToString("F0") ?? "N/A"}");

        // STEP 5: Discover and filter candidates.
        IReadOnlyList<GoogleBooksVolume> selected = [];

        if (hasDiscoveryPreferences)
        {
            var discovered = await ProviderCallGuard.RunAsync(
                GoogleBooksConstants.PROVIDER_NAME,
                () => _discovery.DiscoverAsync(
                    profile,
                    cancellationToken),
                cancellationToken);

            selected = await _filter.FilterInteractedAsync(
                userId,
                discovered,
                cancellationToken);
        }

        // Fall back to general discovery when personalized
        // candidates are unavailable or insufficient.
        if (selected.Count < limit)
        {
            var general = await GetGeneralCandidatesAsync(
                userId,
                cancellationToken);

            selected = selected
                .Concat(general)
                .DistinctBy(
                    book => book.Id,
                    StringComparer.Ordinal)
                .ToArray();
        }

        if (selected.Count == 0)
        {
            return [];
        }

        Console.WriteLine(
            $"[Book Recommendations] Selected candidates: " +
            $"{selected.Count}");

        // STEP 6: Retrieve local review statistics.
        var localReviews = await _reviews.GetBookStatisticsAsync(
            selected.Select(book => book.Id).ToArray(),
            cancellationToken);

        var candidates = new List<RecommendationCandidate>(
            selected.Count);

        var candidateLookup =
            new Dictionary<Guid, GoogleBooksVolume>();

        foreach (var book in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Google Books discovery already returns content
            // metadata, avoiding individual candidate lookups.
            var bookFeatures = ToFeatures(book);

            var info = book.VolumeInfo;

            var externalRating = ValidateBookRating(
                info.AverageRating);

            var externalCount = Math.Max(
                0,
                info.RatingsCount ?? 0);

            localReviews.TryGetValue(
                book.Id,
                out var local);

            candidates.Add(
                RecommendationRankingService.CreateCandidate(
                    bookFeatures,
                    local.Count,
                    local.RatingSum,
                    externalCount,
                    externalRating));

            candidateLookup.Add(
                bookFeatures.MediaId,
                book);
        }

        // STEP 7: Construct the recommendation context.
        var context = RecommendationRankingService.CreateContext(
            profile,
            candidates);

        Console.WriteLine(
            $"[Book Recommendations] Maximum vote count: " +
            $"{context.MaxReviewCount}");

        Console.WriteLine(
            $"[Book Recommendations] Global average rating: " +
            $"{context.GlobalAverageRating:F2}");

        // STEP 8: Run the shared hybrid ranking service.
        var ranked = RecommendationRankingService.Rank(
            context,
            candidates,
            limit);

        // STEP 9: Convert ranked candidates into API responses.
        var recommendations = ranked.Select(result =>
        {
            var book = candidateLookup[result.MediaId];
            var info = book.VolumeInfo;

            return new RecommendedBook(
                GoogleBooksId: book.Id,
                Title: info.Title,
                PosterUrl: GetPosterUrl(book),
                PublishedDate: info.PublishedDate,
                FinalScore: result.FinalScore,
                ContentScore: result.ContentScore,
                PopularityScore: result.PopularityScore,
                RatingQualityScore: result.RatingQualityScore);
        }).ToArray();

        foreach (var recommendation in recommendations.Take(5))
        {
            Console.WriteLine(
                $"[Book Recommendations] {recommendation.Title} | " +
                $"Final: {recommendation.FinalScore:F3} | " +
                $"Content: {recommendation.ContentScore?.ToString("F3") ?? "N/A"} | " +
                $"Popularity: {recommendation.PopularityScore:F3} | " +
                $"Quality: {recommendation.RatingQualityScore:F3}");
        }

        Console.WriteLine(
            $"[Book Recommendations] Returning " +
            $"{recommendations.Length} books.");

        return recommendations;
    }

    // Retrieves general candidates for cold-start and fallback.
    private async Task<IReadOnlyList<GoogleBooksVolume>>
        GetGeneralCandidatesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var discovered = await ProviderCallGuard.RunAsync(
            GoogleBooksConstants.PROVIDER_NAME,
            () => _discovery.DiscoverGeneralAsync(
                cancellationToken),
            cancellationToken);

        return await _filter.FilterInteractedAsync(
            userId,
            discovered,
            cancellationToken);
    }

    // Maps provider metadata into recommendation features.
    private static MediaFeatures ToFeatures(
        GoogleBooksVolume book)
    {
        return RecommendationContentMapper.Book(
            CreateCandidateId(book.Id),
            book);
    }

    // Google Books ratings already use a 1-5 scale.
    private static float? ValidateBookRating(float? rating)
    {
        if (!rating.HasValue ||
            !float.IsFinite(rating.Value) ||
            rating.Value < 1f ||
            rating.Value > 5f)
        {
            return null;
        }

        return rating.Value;
    }

    // Returns the available book cover URL.
    private static string? GetPosterUrl(
        GoogleBooksVolume book)
    {
        var links = book.VolumeInfo.ImageLinks;

        var url = !string.IsNullOrWhiteSpace(links?.Thumbnail)
            ? links.Thumbnail
            : links?.SmallThumbnail;

        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        // Avoid mixed-content issues in the web application.
        if (url.StartsWith(
            "http://",
            StringComparison.OrdinalIgnoreCase))
        {
            return "https://" + url[7..];
        }

        return url;
    }

    // Generates a stable ID unique to the provider and media type.
    private static Guid CreateCandidateId(string googleBooksId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(
                $"googlebooks:book:{googleBooksId}"));

        return new Guid(
            bytes.AsSpan(0, 16));
    }
}
