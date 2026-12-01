using Backend.Providers.GoogleBooks;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Discovery;

public sealed class BookCandidateFilterService
{
    private readonly PaletteDbContext _dbContext;

    public BookCandidateFilterService(
        PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
    }

    // Excludes books the user has already interacted with.
    public async Task<IReadOnlyList<GoogleBooksVolume>>
        FilterInteractedAsync(
            Guid userId,
            IEnumerable<GoogleBooksVolume> candidates,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        // Remove invalid and duplicate candidates.
        var candidateList = candidates
            .Where(book =>
                !string.IsNullOrWhiteSpace(book.Id))
            .DistinctBy(
                book => book.Id,
                StringComparer.Ordinal)
            .ToArray();

        if (candidateList.Length == 0)
        {
            return [];
        }

        var candidateIds = candidateList
            .Select(book => book.Id)
            .ToArray();

        // Retrieve media already associated with this user.
        var knownMediaIds = _dbContext.UserMediaLogs
            .Where(log => log.UserId == userId)
            .Select(log => log.MediaId)
            .Union(_dbContext.CollectionItems
                .Where(item =>
                    item.Collection.UserId == userId)
                .Select(item => item.MediaId))
            .Union(_dbContext.Reviews
                .Where(review =>
                    review.UserId == userId)
                .Select(review => review.MediaId));

        // Match local media records to Google Books volume IDs.
        var excludedIds = await _dbContext.Books
            .AsNoTracking()
            .Where(book =>
                book.GoogleBooksId != null &&
                candidateIds.Contains(book.GoogleBooksId) &&
                knownMediaIds.Contains(book.MediaId))
            .Select(book => book.GoogleBooksId!)
            .Distinct()
            .ToListAsync(cancellationToken);

        var excluded = excludedIds.ToHashSet(
            StringComparer.Ordinal);

        // Return only previously unassociated books.
        return candidateList
            .Where(book => !excluded.Contains(book.Id))
            .ToArray();
    }
}