using Backend.Providers;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations.Discovery;

public static class RecommendationCandidateSelectionService
{
    public static string[] GetPreferredGenres(
        UserPreferenceProfile profile)
    {
        return profile.GenrePreferences
            .Where(genre => genre.Value > 0)
            .OrderByDescending(genre => genre.Value)
            .Select(genre => genre.Key)
            .Take(3)
            .ToArray();
    }

    public static bool HasCommonContentPreferences(
        UserPreferenceProfile profile)
    {
        return profile.AuthorPreferences.Values.Any(weight => weight > 0) ||
            profile.DirectorPreferences.Values.Any(weight => weight > 0) ||
            profile.StudioPreferences.Values.Any(weight => weight > 0);
    }

    public static async Task<IReadOnlyList<TCandidate>>
        SelectAsync<TCandidate>(
            Guid userId,
            string provider,
            bool hasPreferences,
            Func<CancellationToken,
                Task<IReadOnlyList<TCandidate>>> discoverPersonalized,
            Func<CancellationToken,
                Task<IReadOnlyList<TCandidate>>> discoverGeneral,
            Func<Guid, IEnumerable<TCandidate>, CancellationToken,
                Task<IReadOnlyList<TCandidate>>> filter,
            CancellationToken cancellationToken,
            int minimumCandidates = 1,
            Func<IReadOnlyList<TCandidate>,
                IReadOnlyList<TCandidate>,
                IReadOnlyList<TCandidate>>? merge = null)
    {
        IReadOnlyList<TCandidate> selected = [];

        if (hasPreferences)
        {
            selected = await DiscoverAndFilterAsync(
                discoverPersonalized);
        }

        if (selected.Count < minimumCandidates)
        {
            var general = await DiscoverAndFilterAsync(
                discoverGeneral);

            selected = merge is null
                ? general
                : merge(selected, general);
        }

        return selected;

        async Task<IReadOnlyList<TCandidate>>
            DiscoverAndFilterAsync(
                Func<CancellationToken,
                    Task<IReadOnlyList<TCandidate>>> discover)
        {
            var candidates = await ProviderCallGuard.RunAsync(
                provider,
                () => discover(cancellationToken),
                cancellationToken);

            return await filter(
                userId, candidates, cancellationToken);
        }
    }
}