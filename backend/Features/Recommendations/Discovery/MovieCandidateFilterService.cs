
using Backend.Providers.Tmdb;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Discovery;

public sealed class MovieCandidateFilterService
{
    private readonly PaletteDbContext _dbContext;

    public MovieCandidateFilterService(PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    // Excludes movies the user has already completed.
    public async Task<IReadOnlyList<TmdbMovieSummary>> FilterCompletedAsync(
        Guid userId,
        IEnumerable<TmdbMovieSummary> candidates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var candidateList = candidates
            .Where(movie => movie.Id > 0)
            .DistinctBy(movie => movie.Id)
            .ToArray();

        if (candidateList.Length == 0)
        {
            return [];
        }

        var candidateIds = candidateList
            .Select(movie => movie.Id)
            .ToArray();

        // Find completed movies belonging to this user.
        // Match local movie records to external TMDB IDs.
        var completedIds = await (
            from log in _dbContext.UserMediaLogs.AsNoTracking()
            join movie in _dbContext.Movies.AsNoTracking()
                on log.MediaId equals movie.MediaId
            where log.UserId == userId
                && log.Status != null
                && log.Status.Trim().ToLower() == "completed"
                && candidateIds.Contains(movie.TmdbMovieId)
            select movie.TmdbMovieId
        ).Distinct().ToListAsync(cancellationToken);

        var excludedIds = completedIds.ToHashSet();

        return candidateList
            .Where(movie => !excludedIds.Contains(movie.Id))
            .ToArray();
    }

    public async Task<IReadOnlyList<TmdbMovieSummary>> FilterInteractedAsync(
    Guid userId,
    IEnumerable<TmdbMovieSummary> candidates,
    CancellationToken cancellationToken = default)
    {
        var candidateList = candidates.ToArray();

        if (candidateList.Length == 0)
            return candidateList;

        var candidateIds = candidateList
            .Select(movie => movie.Id)
            .Distinct()
            .ToArray();

        var knownMediaIds = _dbContext.UserMediaLogs
            .Where(log => log.UserId == userId).Select(log => log.MediaId)
            .Union(_dbContext.CollectionItems
                .Where(item => item.Collection.UserId == userId).Select(item => item.MediaId))
            .Union(_dbContext.Reviews
                .Where(review => review.UserId == userId).Select(review => review.MediaId));

        var excludedIds = await _dbContext.Movies
            .Where(movie => candidateIds.Contains(movie.TmdbMovieId)
                && knownMediaIds.Contains(movie.MediaId))
            .Select(movie => movie.TmdbMovieId)
            .ToListAsync(cancellationToken);

        var excluded = excludedIds.ToHashSet();

        return candidateList
            .Where(movie => !excluded.Contains(movie.Id))
            .ToArray();
    }
}