using Backend.Constants;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations;

public sealed record RecommendedVideoGame(
    int IgdbVideoGameId,
    string Title,
    string? CoverImageUrl,
    string? ReleaseDate,
    float FinalScore,
    float? ContentScore,
    float PopularityScore,
    float RatingQualityScore
);

public sealed class VideoGameRecommendationOrchestrator(
    RecommendationProfileService profiles,
    IgdbCandidateDiscoveryService discovery,
    RecommendationCandidateFilterService filter,
    ReviewStatisticsService reviews)
{
    public async Task<IReadOnlyList<RecommendedVideoGame>> RecommendVideoGamesAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        RecommendationRankingService.ValidateRequest(userId, limit);

        var profile = await profiles.BuildVideoGameProfileAsync(
            userId, cancellationToken);

        var preferredGenres =
            RecommendationCandidateSelectionService.GetPreferredGenres(profile);

        var selected =
            await RecommendationCandidateSelectionService
                .SelectAsync<IgdbVideoGameSummary>(
                    userId,
                    IgdbConstants.PROVIDER_NAME,
                    preferredGenres.Length > 0,
                    token => discovery.DiscoverVideoGamesAsync(
                        preferredGenres,
                        Math.Clamp(limit * 3, 20, 100),
                        token),
                    discovery.DiscoverGeneralVideoGamesAsync,
                    filter.FilterVideoGamesAsync,
                    cancellationToken,
                    minimumCandidates: limit,
                    merge: (personalized, general) => personalized
                        .Concat(general)
                        .DistinctBy(game => game.Id)
                        .ToArray());

        if (selected.Count == 0)
            return [];

        var localReviews = await reviews.GetVideoGameStatisticsAsync(
            selected.Select(game => game.Id).ToArray(),
            cancellationToken);

        return await RecommendationRankingService.RankCandidatesAsync(
            profile,
            selected,
            (game, _) =>
            {
                var candidateId =
                    RecommendationCandidateId.Game(game.Id);

                var features = new MediaFeatures(
                    candidateId,
                    "game",
                    game.Genres.ToArray(),
                    [],
                    [],
                    [],
                    []);

                localReviews.TryGetValue(game.Id, out var local);

                return Task.FromResult(
                    RecommendationRankingService.CreateCandidate(
                        features,
                        local.Count,
                        local.RatingSum,
                        game.RatingCount,
                        game.Rating));
            },
            (game, result) => new RecommendedVideoGame(
                game.Id,
                game.Name,
                game.CoverImageUrl,
                game.ReleaseDate,
                result.FinalScore,
                result.ContentScore,
                result.PopularityScore,
                result.RatingQualityScore),
            limit,
            cancellationToken);
    }
}