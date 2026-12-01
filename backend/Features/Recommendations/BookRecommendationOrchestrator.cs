using System.Security.Cryptography;
using System.Text;
using Backend.Constants;
using Backend.Providers;
using Backend.Providers.GoogleBooks;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.Hybrid;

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
    private readonly RecommendationProfileService _profiles;
    private readonly BookCandidateDiscoveryService _discovery;
    private readonly BookCandidateFilterService _filter;
    private readonly ReviewStatisticsService _reviews;

    public BookRecommendationOrchestrator(
        RecommendationProfileService profiles,
        BookCandidateDiscoveryService discovery,
        BookCandidateFilterService filter,
        ReviewStatisticsService reviews)
    {
        _profiles = profiles;
        _discovery = discovery;
        _filter = filter;
        _reviews = reviews;
    }

    public async Task<IReadOnlyList<RecommendedBook>> RecommendBooksAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Invalid user ID.", nameof(userId));

        if (limit < 1 || limit > 50)
            throw new ArgumentOutOfRangeException(nameof(limit));

        var profile = await _profiles.BuildBookProfileAsync(
            userId, cancellationToken);

        var hasDiscoveryPreferences =
            profile.GenrePreferences.Values.Any(weight => weight > 0f) ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0f) ||
            profile.PublisherPreferences.Values.Any(weight => weight > 0f);

        IReadOnlyList<GoogleBooksVolume> selected = [];

        if (hasDiscoveryPreferences)
        {
            var discovered = await ProviderCallGuard.RunAsync(
                GoogleBooksConstants.PROVIDER_NAME,
                () => _discovery.DiscoverAsync(
                    profile, cancellationToken),
                cancellationToken);

            selected = await _filter.FilterInteractedAsync(
                userId, discovered, cancellationToken);
        }

        // Supplement insufficient personalized candidates.
        if (selected.Count < limit)
        {
            var general = await GetGeneralCandidatesAsync(
                userId, cancellationToken);

            selected = selected
                .Concat(general)
                .DistinctBy(book => book.Id, StringComparer.Ordinal)
                .ToArray();
        }

        if (selected.Count == 0)
            return [];

        var localReviews = await _reviews.GetBookStatisticsAsync(
            selected.Select(book => book.Id).ToArray(),
            cancellationToken);

        var candidates = new List<RecommendationCandidate>(selected.Count);
        var candidateLookup = new Dictionary<Guid, GoogleBooksVolume>();

        foreach (var book in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Discovery already provides book content metadata.
            var features = ToFeatures(book);
            var info = book.VolumeInfo;

            var externalRating = ValidateBookRating(info.AverageRating);
            var externalCount = Math.Max(0, info.RatingsCount ?? 0);

            localReviews.TryGetValue(book.Id, out var local);

            candidates.Add(
                RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    externalCount,
                    externalRating));

            candidateLookup.Add(features.MediaId, book);
        }

        var context = RecommendationRankingService.CreateContext(
            profile, candidates);

        var ranked = RecommendationRankingService.Rank(
            context, candidates, limit);

        return ranked.Select(result =>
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
    }

    private async Task<IReadOnlyList<GoogleBooksVolume>>
        GetGeneralCandidatesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var discovered = await ProviderCallGuard.RunAsync(
            GoogleBooksConstants.PROVIDER_NAME,
            () => _discovery.DiscoverGeneralAsync(cancellationToken),
            cancellationToken);

        return await _filter.FilterInteractedAsync(
            userId, discovered, cancellationToken);
    }

    private static MediaFeatures ToFeatures(GoogleBooksVolume book)
    {
        return RecommendationContentMapper.Book(
            CreateCandidateId(book.Id), book);
    }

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

    private static string? GetPosterUrl(GoogleBooksVolume book)
    {
        var links = book.VolumeInfo.ImageLinks;

        var url = !string.IsNullOrWhiteSpace(links?.Thumbnail)
            ? links.Thumbnail
            : links?.SmallThumbnail;

        if (string.IsNullOrWhiteSpace(url))
            return null;

        // Avoid mixed-content issues in the web application.
        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? "https://" + url[7..]
            : url;
    }

    private static Guid CreateCandidateId(string googleBooksId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"googlebooks:book:{googleBooksId}"));

        return new Guid(bytes.AsSpan(0, 16));
    }
}