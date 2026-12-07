using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
using Backend.Providers.Igdb;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Discovery;

public sealed class RecommendationCandidateFilterService
{
    private readonly PaletteDbContext _dbContext;

    public RecommendationCandidateFilterService(
        PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    private IQueryable<Guid> GetKnownMediaIds(Guid userId)
    {
        return _dbContext.UserMediaLogs
            .Where(log => log.UserId == userId)
            .Select(log => log.MediaId)
            .Union(_dbContext.CollectionItems
                .Where(item => item.Collection.UserId == userId)
                .Select(item => item.MediaId))
            .Union(_dbContext.Reviews
                .Where(review => review.UserId == userId)
                .Select(review => review.MediaId));
    }

    public Task<IReadOnlyList<TmdbMovieSummary>>
        FilterMoviesAsync(
            Guid userId,
            IEnumerable<TmdbMovieSummary> candidates,
            CancellationToken cancellationToken = default)
    {
        var knownMediaIds = GetKnownMediaIds(userId);

        return FilterAsync(
            candidates,
            movie => movie.Id,
            ids => _dbContext.Movies
                .Where(movie =>
                    ids.Contains(movie.TmdbMovieId) &&
                    knownMediaIds.Contains(movie.MediaId))
                .Select(movie => movie.TmdbMovieId),
            cancellationToken);
    }

    public Task<IReadOnlyList<TmdbTvSummary>>
        FilterTvAsync(
            Guid userId,
            IEnumerable<TmdbTvSummary> candidates,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var knownMediaIds = GetKnownMediaIds(userId);

        return FilterAsync(
            candidates
                .Where(tv => tv.Id > 0)
                .DistinctBy(tv => tv.Id),
            tv => tv.Id,
            ids => _dbContext.TvShows
                .AsNoTracking()
                .Where(tv =>
                    ids.Contains(tv.TmdbTvId) &&
                    knownMediaIds.Contains(tv.MediaId))
                .Select(tv => tv.TmdbTvId),
            cancellationToken);
    }

    public Task<IReadOnlyList<GoogleBooksVolume>>
        FilterBooksAsync(
            Guid userId,
            IEnumerable<GoogleBooksVolume> candidates,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var knownMediaIds = GetKnownMediaIds(userId);

        return FilterAsync(
            candidates
                .Where(book =>
                    !string.IsNullOrWhiteSpace(book.Id))
                .DistinctBy(
                    book => book.Id,
                    StringComparer.Ordinal),
            book => book.Id,
            ids => _dbContext.Books
                .AsNoTracking()
                .Where(book =>
                    book.GoogleBooksId != null &&
                    ids.Contains(book.GoogleBooksId) &&
                    knownMediaIds.Contains(book.MediaId))
                .Select(book => book.GoogleBooksId!),
            cancellationToken,
            StringComparer.Ordinal);
    }

    public Task<IReadOnlyList<IgdbVideoGameSummary>>
        FilterVideoGamesAsync(
            Guid userId,
            IEnumerable<IgdbVideoGameSummary> candidates,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var knownMediaIds = GetKnownMediaIds(userId);

        return FilterAsync(
            candidates
                .Where(game => game.Id > 0)
                .DistinctBy(game => game.Id),
            game => game.Id,
            ids => _dbContext.Games
                .AsNoTracking()
                .Where(game =>
                    ids.Contains(game.IgdbGameId) &&
                    knownMediaIds.Contains(game.MediaId))
                .Select(game => game.IgdbGameId),
            cancellationToken);
    }

    public Task<IReadOnlyList<TmdbMovieSummary>>
        FilterCompletedMoviesAsync(
            Guid userId,
            IEnumerable<TmdbMovieSummary> candidates,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        return FilterAsync(
            candidates
                .Where(movie => movie.Id > 0)
                .DistinctBy(movie => movie.Id),
            movie => movie.Id,
            ids =>
                from log in _dbContext.UserMediaLogs.AsNoTracking()
                join movie in _dbContext.Movies.AsNoTracking()
                    on log.MediaId equals movie.MediaId
                where log.UserId == userId
                    && log.Status != null
                    && log.Status.Trim().ToLower() == "completed"
                    && ids.Contains(movie.TmdbMovieId)
                select movie.TmdbMovieId,
            cancellationToken);
    }

    private static async Task<IReadOnlyList<TCandidate>>
        FilterAsync<TCandidate, TId>(
            IEnumerable<TCandidate> candidates,
            Func<TCandidate, TId> getId,
            Func<TId[], IQueryable<TId>> getExcludedIds,
            CancellationToken cancellationToken,
            IEqualityComparer<TId>? comparer = null)
        where TId : notnull
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var candidateList = candidates.ToArray();

        if (candidateList.Length == 0)
            return [];

        var candidateIds = candidateList
            .Select(getId)
            .Distinct(comparer)
            .ToArray();

        var excludedIds = await getExcludedIds(candidateIds)
            .Distinct()
            .ToListAsync(cancellationToken);

        var excluded = excludedIds.ToHashSet(comparer);

        return candidateList
            .Where(candidate =>
                !excluded.Contains(getId(candidate)))
            .ToArray();
    }
}