using Backend.Providers.Tmdb;

namespace Backend.Features.Recommendations.Discovery;

public sealed class TmdbCandidateDiscoveryService
{
    private readonly TmdbClient _tmdb;

    private const int MaxPreferredGenres = 3;
    private const int MaxGeneralPages = 5;

    public TmdbCandidateDiscoveryService(TmdbClient tmdb)
    {
        ArgumentNullException.ThrowIfNull(tmdb);
        _tmdb = tmdb;
    }

    public Task<IReadOnlyList<TmdbMovieSummary>> DiscoverMoviesAsync(
        IEnumerable<string> preferredGenres,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        return DiscoverByGenresAsync<TmdbMovieSummary>(
            preferredGenres,
            page,
            async (genres, token) =>
                await _tmdb.ResolveMovieGenreIdsAsync(genres, token),
            async (genreId, pageNumber, token) =>
            {
                var response = await _tmdb.DiscoverMoviesAsync(
                    new[] { genreId }, pageNumber, token);

                return response.Results;
            },
            movie => movie.Id,
            cancellationToken);
    }

    public Task<IReadOnlyList<TmdbTvSummary>> DiscoverTvAsync(
        IEnumerable<string> preferredGenres,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        return DiscoverByGenresAsync<TmdbTvSummary>(
            preferredGenres,
            page,
            async (genres, token) =>
                await _tmdb.ResolveTvGenreIdsAsync(genres, token),
            async (genreId, pageNumber, token) =>
            {
                var response = await _tmdb.DiscoverTvAsync(
                    new[] { genreId }, pageNumber, token);

                return response.Results;
            },
            tv => tv.Id,
            cancellationToken);
    }

    public Task<IReadOnlyList<TmdbMovieSummary>>
        DiscoverGeneralMoviesAsync(
            CancellationToken cancellationToken = default)
    {
        return DiscoverGeneralAsync<TmdbMovieSummary>(
            async (page, token) =>
            {
                var response = await _tmdb.DiscoverPopularMoviesAsync(
                    page, token);

                return (response.Results, response.TotalPages);
            },
            movie => movie.Id,
            cancellationToken);
    }

    public Task<IReadOnlyList<TmdbTvSummary>>
        DiscoverGeneralTvAsync(
            CancellationToken cancellationToken = default)
    {
        return DiscoverGeneralAsync<TmdbTvSummary>(
            async (page, token) =>
            {
                var response = await _tmdb.DiscoverPopularTvAsync(
                    page, token);

                return (response.Results, response.TotalPages);
            },
            tv => tv.Id,
            cancellationToken);
    }

    private static async Task<IReadOnlyList<TCandidate>>
        DiscoverByGenresAsync<TCandidate>(
            IEnumerable<string> preferredGenres,
            int page,
            Func<string[], CancellationToken,
                Task<IReadOnlyList<int>>> resolveGenres,
            Func<int, int, CancellationToken,
                Task<IReadOnlyList<TCandidate>>> discover,
            Func<TCandidate, int> getId,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preferredGenres);

        if (page < 1 || page > 500)
            throw new ArgumentOutOfRangeException(nameof(page));

        var genres = preferredGenres
            .Where(genre => !string.IsNullOrWhiteSpace(genre))
            .Select(genre => genre.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxPreferredGenres)
            .ToArray();

        if (genres.Length == 0)
            return [];

        var genreIds = await resolveGenres(
            genres, cancellationToken);

        var candidates = new Dictionary<int, TCandidate>();

        foreach (var genreId in genreIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var results = await discover(
                genreId, page, cancellationToken);

            AddCandidates(candidates, results, getId);
        }

        return candidates.Values.ToArray();
    }

    private static async Task<IReadOnlyList<TCandidate>>
        DiscoverGeneralAsync<TCandidate>(
            Func<int, CancellationToken,
                Task<(IReadOnlyList<TCandidate> Results,
                    int TotalPages)>> discover,
            Func<TCandidate, int> getId,
            CancellationToken cancellationToken)
    {
        var candidates = new Dictionary<int, TCandidate>();

        for (int page = 1; page <= MaxGeneralPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (results, totalPages) = await discover(
                page, cancellationToken);

            AddCandidates(candidates, results, getId);

            if (page >= totalPages || results.Count == 0)
                break;
        }

        return candidates.Values.ToArray();
    }

    private static void AddCandidates<TCandidate>(
        Dictionary<int, TCandidate> candidates,
        IEnumerable<TCandidate> results,
        Func<TCandidate, int> getId)
    {
        foreach (var candidate in results)
        {
            var id = getId(candidate);

            if (id > 0)
                candidates.TryAdd(id, candidate);
        }
    }
}