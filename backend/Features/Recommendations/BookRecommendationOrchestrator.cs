
using Backend.Constants;
using Backend.Providers;
using Backend.Providers.GoogleBooks;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;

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
    private readonly RecommendationCandidateFilterService _filter;
    private readonly ReviewStatisticsService _reviews;

    public BookRecommendationOrchestrator(
        RecommendationProfileService profiles,
        BookCandidateDiscoveryService discovery,
        RecommendationCandidateFilterService filter,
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
        RecommendationRankingService.ValidateRequest(userId, limit);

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

            selected = await _filter.FilterBooksAsync(
                userId, discovered, cancellationToken);
        }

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

        return await RecommendationRankingService.RankCandidatesAsync(
            profile,
            selected,
            (book, token) =>
            {
                var candidateId = RecommendationCandidateId.Book(book.Id);

                var features = RecommendationContentMapper.Book(
                    candidateId, book);

                var info = book.VolumeInfo;

                var externalRating = ValidateBookRating(info.AverageRating);
                var externalCount = Math.Max(0, info.RatingsCount ?? 0);

                localReviews.TryGetValue(book.Id, out var local);

                var candidate = RecommendationRankingService.CreateCandidate(
                    features,
                    local.Count,
                    local.RatingSum,
                    externalCount,
                    externalRating);

                return Task.FromResult(candidate);
            },
            (book, result) => new RecommendedBook(
                GoogleBooksId: book.Id,
                Title: book.VolumeInfo.Title,
                PosterUrl: GetPosterUrl(book),
                PublishedDate: book.VolumeInfo.PublishedDate,
                FinalScore: result.FinalScore,
                ContentScore: result.ContentScore,
                PopularityScore: result.PopularityScore,
                RatingQualityScore: result.RatingQualityScore),
            limit,
            cancellationToken);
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

        return await _filter.FilterBooksAsync(
            userId, discovered, cancellationToken);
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

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? "https://" + url[7..]
            : url;
    }
}