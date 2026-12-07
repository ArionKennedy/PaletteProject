
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;
using Palette.Api.MachineLearning.ImplicitFeedback;

namespace Backend.Features.Recommendations.Data;

public sealed class UserInteractionService
{
    private readonly PaletteDbContext _dbContext;

    private const int MaxRecentSelections = 5;

    public UserInteractionService(PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<UserInteraction>> GetInteractionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var interactions = new List<UserInteraction>();

        // Media added to My Library.
        interactions.AddRange(
            await GetLibraryInteractionsAsync(
                userId,
                cancellationToken));

        // Media saved to collections.
        interactions.AddRange(
            await GetCollectionInteractionsAsync(
                userId,
                cancellationToken));

        // Media marked as completed.
        interactions.AddRange(
            await GetCompletedInteractionsAsync(
                userId,
                cancellationToken));

        // Media rated positively.
        interactions.AddRange(
            await GetPositiveReviewInteractionsAsync(
                userId,
                cancellationToken));

        Console.WriteLine(
            $"[UserInteractionService] Total interactions: {interactions.Count}");

        return interactions.AsReadOnly();
    }

    // Retrieves recent movie selections.
    public async Task<IReadOnlyList<(int MovieId, DateTimeOffset OccurredAt)>>
        GetRecentMovieSelectionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        var selections = await GetRecentSelectionsAsync(
            userId,
            "movie",
            cancellationToken);

        return selections
            .Select(item => (
                MovieId: int.TryParse(item.ExternalId, out var id)
                    ? id
                    : 0,
                item.OccurredAt))
            .Where(item => item.MovieId > 0)
            .DistinctBy(item => item.MovieId)
            .ToArray();
    }

    // Retrieves recent TV selections.
    public async Task<IReadOnlyList<(int TvId, DateTimeOffset OccurredAt)>>
        GetRecentTvSelectionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        var selections = await GetRecentSelectionsAsync(
            userId,
            "tv",
            cancellationToken);

        return selections
            .Select(item => (
                TvId: int.TryParse(item.ExternalId, out var id)
                    ? id
                    : 0,
                item.OccurredAt))
            .Where(item => item.TvId > 0)
            .DistinctBy(item => item.TvId)
            .ToArray();
    }

    // Retrieves recent book selections.
    public async Task<IReadOnlyList<(string BookId, DateTimeOffset OccurredAt)>>
        GetRecentBookSelectionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        var selections = await GetRecentSelectionsAsync(
            userId,
            "book",
            cancellationToken);

        return selections
            .Where(item =>
                !string.IsNullOrWhiteSpace(item.ExternalId))
            .Select(item => (
                BookId: item.ExternalId,
                item.OccurredAt))
            .ToArray();
    }

    public async Task<IReadOnlyList<(int VideoGameId, DateTimeOffset OccurredAt)>>
        GetRecentVideoGameSelectionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        var selections = await GetRecentSelectionsAsync(
            userId,
            "game",
            cancellationToken);

        return selections
            .Select(item => (
                VideoGameId: int.TryParse(item.ExternalId, out var id)
                    ? id
                    : 0,
                item.OccurredAt))
            .Where(item => item.VideoGameId > 0)
            .DistinctBy(item => item.VideoGameId)
            .ToArray();
    }

    // Retrieves the most recent distinct selections
    // for a specific media type.
    private async Task<IReadOnlyList<(
        string ExternalId,
        DateTimeOffset OccurredAt)>>
        GetRecentSelectionsAsync(
            Guid userId,
            string mediaType,
            CancellationToken cancellationToken)
    {
        var selections = await _dbContext.SearchInteractions
            .AsNoTracking()
            .Where(interaction =>
                interaction.UserId == userId &&
                interaction.MediaType == mediaType &&
                interaction.Type == InteractionType.SearchSelection)
            .GroupBy(interaction => interaction.ExternalId)
            .OrderByDescending(group =>
                group.Max(interaction => interaction.OccurredAt))
            .ThenBy(group => group.Key)
            .Select(group => new
            {
                ExternalId = group.Key,
                OccurredAt = group.Max(
                    interaction => interaction.OccurredAt)
            })
            .Take(MaxRecentSelections)
            .ToListAsync(cancellationToken);

        return selections
            .Select(item => (
                item.ExternalId,
                item.OccurredAt))
            .ToArray();
    }

    // My Library is backed by USER_MEDIA_LOGS.
    // Any existing library log represents a saved item,
    // regardless of its completion status.
    private async Task<IEnumerable<UserInteraction>>
        GetLibraryInteractionsAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var items = await _dbContext.UserMediaLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId)
            .GroupBy(log => log.MediaId)
            .Select(group => new
            {
                MediaId = group.Key,
                LoggedAt = group.Max(log => log.LoggedAt)
            })
            .ToListAsync(cancellationToken);

        Console.WriteLine(
            $"[UserInteractionService] Library items: {items.Count}");

        return items.Select(item => new UserInteraction(
            userId,
            item.MediaId,
            InteractionType.Stored,
            ToUtcTimestamp(item.LoggedAt)));
    }

    // Collection membership is another saved-item signal.
    private async Task<IEnumerable<UserInteraction>>
        GetCollectionInteractionsAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        // InteractionScorer keeps the latest Stored date
        // across all sources.

        var items = await _dbContext.CollectionItems
            .AsNoTracking()
            .Where(item => item.Collection.UserId == userId)
            .Select(item => new
            {
                item.MediaId,
                item.AddedAt
            })
            .ToListAsync(cancellationToken);

        Console.WriteLine(
            $"[UserInteractionService] Additional collection items: {items.Count}");

        return items.Select(item => new UserInteraction(
            userId,
            item.MediaId,
            InteractionType.Stored,
            ToUtcTimestamp(item.AddedAt)));
    }

    // Completion is an additional interaction,
    // not a requirement for appearing in My Library.
    private async Task<IEnumerable<UserInteraction>>
        GetCompletedInteractionsAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var logs = await _dbContext.UserMediaLogs
            .AsNoTracking()
            .Where(log =>
                log.UserId == userId &&
                log.Status != null &&
                log.Status.Trim().ToLower() == "completed")
            .Select(log => new
            {
                log.MediaId,
                log.LoggedAt
            })
            .ToListAsync(cancellationToken);

        Console.WriteLine(
            $"[UserInteractionService] Completed items: {logs.Count}");

        return logs.Select(log => new UserInteraction(
            userId,
            log.MediaId,
            InteractionType.Completed,
            ToUtcTimestamp(log.LoggedAt)));
    }

    // Positive ratings strengthen preferences.
    private async Task<IEnumerable<UserInteraction>>
        GetPositiveReviewInteractionsAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        var reviews = await _dbContext.Reviews
            .AsNoTracking()
            .Where(review =>
                review.UserId == userId &&
                review.Rating >= 4 &&
                review.Rating <= 5)
            .Select(review => new
            {
                review.MediaId,
                review.CreatedAt
            })
            .ToListAsync(cancellationToken);

        Console.WriteLine(
            $"[UserInteractionService] Positive reviews: {reviews.Count}");

        return reviews.Select(review => new UserInteraction(
            userId,
            review.MediaId,
            InteractionType.PositiveReview,
            ToUtcTimestamp(review.CreatedAt)));
    }

    private static DateTimeOffset ToUtcTimestamp(
        DateTime timestamp)
    {
        return timestamp.Kind == DateTimeKind.Unspecified
            ? new DateTimeOffset(timestamp, TimeSpan.Zero)
            : new DateTimeOffset(timestamp).ToUniversalTime();
    }
}
