using Backend.Providers.Tmdb;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Discovery;

public sealed class TvCandidateFilterService
{
    private readonly PaletteDbContext _dbContext;

    public TvCandidateFilterService(PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    // Excludes TV shows the user has already interacted with.
    public async Task<IReadOnlyList<TmdbTvSummary>> FilterInteractedAsync(
        Guid userId,
        IEnumerable<TmdbTvSummary> candidates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var candidateList = candidates
            .Where(tv => tv.Id > 0)
            .DistinctBy(tv => tv.Id)
            .ToArray();

        if (candidateList.Length == 0)
        {
            return [];
        }

        var candidateIds = candidateList
            .Select(tv => tv.Id)
            .ToArray();

        // Retrieve media already associated with this user.
        var knownMediaIds = _dbContext.UserMediaLogs
            .Where(log => log.UserId == userId)
            .Select(log => log.MediaId)
            .Union(_dbContext.CollectionItems
                .Where(item => item.Collection.UserId == userId)
                .Select(item => item.MediaId))
            .Union(_dbContext.Reviews
                .Where(review => review.UserId == userId)
                .Select(review => review.MediaId));

        // Match local media records to external TMDB TV IDs.
        var excludedIds = await _dbContext.TvShows
            .AsNoTracking()
            .Where(tv =>
                candidateIds.Contains(tv.TmdbTvId) &&
                knownMediaIds.Contains(tv.MediaId))
            .Select(tv => tv.TmdbTvId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var excluded = excludedIds.ToHashSet();

        return candidateList
            .Where(tv => !excluded.Contains(tv.Id))
            .ToArray();
    }
}