using Backend.Providers.Tmdb;

namespace Backend.Features.Recommendations.Discovery;

public sealed class TvCandidateDiscoveryService
{
    private readonly TmdbClient _tmdbClient;

    public TvCandidateDiscoveryService(TmdbClient tmdbClient)
    {
        ArgumentNullException.ThrowIfNull(tmdbClient);
        _tmdbClient = tmdbClient;
    }

    // Discovers TV candidates from a user's preferred genres.
    // Candidates are not persisted to PostgreSQL.
    public async Task<IReadOnlyList<TmdbTvSummary>> DiscoverAsync(
        IEnumerable<string> preferredGenres,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferredGenres);

        if (page < 1 || page > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(page));
        }

        var genres = preferredGenres
            .Where(genre => !string.IsNullOrWhiteSpace(genre))
            .Select(genre => genre.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToArray();

        if (genres.Length == 0)
        {
            return [];
        }

        // Convert genre names to TMDB TV genre IDs.
        var genreIds = await _tmdbClient.ResolveTvGenreIdsAsync(
            genres,
            cancellationToken);

        if (genreIds.Count == 0)
        {
            return [];
        }

        var candidates = new Dictionary<int, TmdbTvSummary>();

        // Discover TV shows for each preferred genre separately.
        // This allows a TV show to match any preferred genre.
        foreach (var genreId in genreIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var response = await _tmdbClient.DiscoverTvAsync(
                new[] { genreId },
                page,
                cancellationToken);

            foreach (var tv in response.Results)
            {
                if (tv.Id <= 0)
                {
                    continue;
                }

                // Prevent duplicate TV candidates.
                candidates.TryAdd(tv.Id, tv);
            }
        }

        return candidates.Values.ToArray();
    }
}