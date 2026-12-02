
using Backend.Constants;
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

public sealed class BookRecommendationOrchestrator(
    RecommendationProfileService profiles,
    BookCandidateDiscoveryService discovery,
    RecommendationCandidateFilterService filter,
    ReviewStatisticsService reviews)
{
    public async Task<IReadOnlyList<RecommendedBook>> RecommendBooksAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await profiles.BuildBookProfileAsync(
            userId, cancellationToken);

        var hasDiscoveryPreferences =
            profile.GenrePreferences.Values.Any(weight => weight > 0f) ||
            profile.AuthorPreferences.Values.Any(weight => weight > 0f) ||
            profile.PublisherPreferences.Values.Any(weight => weight > 0f);

        var selected =
            await RecommendationCandidateSelectionService
                .SelectAsync<GoogleBooksVolume>(
                    userId,
                    GoogleBooksConstants.PROVIDER_NAME,
                    hasDiscoveryPreferences,
                    token => discovery.DiscoverAsync(profile, token),
                    discovery.DiscoverGeneralAsync,
                    filter.FilterBooksAsync,
                    cancellationToken,
                    minimumCandidates: limit,
                    merge: (personalized, general) => personalized
                        .Concat(general)
                        .DistinctBy(book => book.Id, StringComparer.Ordinal)
                        .ToArray());

        if (selected.Count == 0)
            return [];

        var localReviews = await reviews.GetBookStatisticsAsync(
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

                localReviews.TryGetValue(book.Id, out var local);

                return Task.FromResult(
                    RecommendationRankingService.CreateCandidate(
                        features,
                        local.Count,
                        local.RatingSum,
                        Math.Max(0, info.RatingsCount ?? 0),
                        ValidateBookRating(info.AverageRating)));
            },
            (book, result) => new RecommendedBook(
                book.Id,
                book.VolumeInfo.Title,
                GetPosterUrl(book),
                book.VolumeInfo.PublishedDate,
                result.FinalScore,
                result.ContentScore,
                result.PopularityScore,
                result.RatingQualityScore),
            limit,
            cancellationToken);
    }

    private static float? ValidateBookRating(float? rating)
    {
        return rating is >= 1f and <= 5f
            ? rating
            : null;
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