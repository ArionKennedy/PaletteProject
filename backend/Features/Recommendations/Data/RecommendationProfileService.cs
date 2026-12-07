using Palette.Api.MachineLearning.ContentBased;
using Palette.Api.MachineLearning.ImplicitFeedback;
using Backend.Providers.Igdb;

namespace Backend.Features.Recommendations.Data;

public sealed class RecommendationProfileService
{
    private readonly UserInteractionService _interactions;
    private readonly MediaMetadataService _metadata;

    public RecommendationProfileService(
        UserInteractionService interactions,
        MediaMetadataService metadata)
    {
        _interactions = interactions;
        _metadata = metadata;
    }

    public Task<UserPreferenceProfile> BuildMovieProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return BuildProfileAsync(
            userId,
            null,
            _interactions.GetRecentMovieSelectionsAsync,
            async (id, token) =>
            {
                var details = await _metadata.GetMovieDetailsAsync(id, token);

                return details is null
                    ? null
                    : RecommendationContentMapper.Movie(
                        RecommendationCandidateId.Movie(id),
                        details);
            },
            cancellationToken);
    }

    public Task<UserPreferenceProfile> BuildTvProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return BuildProfileAsync(
            userId,
            "tv",
            _interactions.GetRecentTvSelectionsAsync,
            async (id, token) =>
            {
                var details = await _metadata.GetTvDetailsAsync(id, token);

                return details is null
                    ? null
                    : RecommendationContentMapper.Tv(
                        RecommendationCandidateId.Tv(id),
                        details);
            },
            cancellationToken);
    }

    public Task<UserPreferenceProfile> BuildBookProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return BuildProfileAsync(
            userId,
            "book",
            _interactions.GetRecentBookSelectionsAsync,
            async (id, token) =>
            {
                var details = await _metadata.GetBookDetailsAsync(id, token);

                return details is null
                    ? null
                    : RecommendationContentMapper.Book(
                        RecommendationCandidateId.Book(id),
                        details);
            },
            cancellationToken);
    }

    public Task<UserPreferenceProfile> BuildVideoGameProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return BuildProfileAsync(
            userId,
            "game",
            _interactions.GetRecentVideoGameSelectionsAsync,
            async (id, token) =>
            {
                var details = await _metadata.TryGetGameDetailsAsync(
                    id, token);

                return details is null
                    ? null
                    : RecommendationContentMapper.Game(
                        RecommendationCandidateId.Game(id),
                        details);
            },
            cancellationToken);
    }

    private async Task<UserPreferenceProfile> BuildProfileAsync<TId>(
        Guid userId,
        string? mediaType,
        Func<Guid, CancellationToken,
            Task<IReadOnlyList<(TId Id, DateTimeOffset OccurredAt)>>> getSelections,
        Func<TId, CancellationToken, Task<MediaFeatures?>> getFeatures,
        CancellationToken cancellationToken)
    {
        var interactions = await _interactions.GetInteractionsAsync(
            userId, cancellationToken);

        var mediaIds = interactions
            .OrderByDescending(interaction => interaction.OccurredAt)
            .ThenBy(interaction => interaction.MediaId)
            .Select(interaction => interaction.MediaId)
            .Distinct()
            .ToArray();

        var features = await _metadata.GetMediaFeaturesAsync(
            mediaIds, cancellationToken, mediaType);

        var featureLookup = features
            .Where(feature =>
                mediaType is null || feature.MediaType == mediaType)
            .ToDictionary(feature => feature.MediaId);

        var relevantInteractions = mediaType is null
            ? interactions
            : interactions
                .Where(interaction =>
                    featureLookup.ContainsKey(interaction.MediaId))
                .ToArray();

        var scorer = new InteractionScorer();

        var weightedInteractions = scorer
            .BuildWeightedInteractions(
                userId, relevantInteractions, featureLookup)
            .ToList();

        var selections = await getSelections(
            userId, cancellationToken);

        foreach (var (id, occurredAt) in selections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var selectedFeatures = await getFeatures(
                id, cancellationToken);

            if (selectedFeatures is not null)
            {
                weightedInteractions.Add(
                    new WeightedMediaInteraction(
                        selectedFeatures,
                        scorer.GetWeight(
                            InteractionType.SearchSelection,
                            occurredAt)));
            }
        }

        return UserProfileBuilder.Build(
            userId, weightedInteractions);
    }
}