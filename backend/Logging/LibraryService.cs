
using System.Globalization;
using Backend.Constants;
using Backend.Features.Lookup;
using Backend.Shared.Errors;
using Backend.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.Models;

namespace Palette.Api.Logging;

public sealed record LibraryPage(IReadOnlyList<MediaLookupResult> Items, int Page, bool HasMore);
public sealed record LibraryCounts(int Movie, int Tv, int Book, int Game);
public sealed record LibrarySavedStatus(bool Saved);
public sealed record LibraryPreviews(
    IReadOnlyList<MediaSearchResult> Movie,
    IReadOnlyList<MediaSearchResult> Tv,
    IReadOnlyList<MediaSearchResult> Book,
    IReadOnlyList<MediaSearchResult> Game);

public sealed class LibraryService(PaletteDbContext db, LookupService lookup)
{
    private const int PageSize = 50;
    private const int PreviewSize = 12;

    public async Task<LibraryCounts> GetCounts(Guid userId, CancellationToken cancellationToken)
    {
        var counts = await db.UserMediaLogs
            .Where(log => log.UserId == userId)
            .Where(log =>
                (log.Media.MediaType == MediaType.Movie && log.Media.Movie != null)
                || (log.Media.MediaType == MediaType.TVShow && log.Media.TvShow != null)
                || (log.Media.MediaType == MediaType.Book && log.Media.Book != null)
                || (log.Media.MediaType == MediaType.Game && log.Media.Game != null))
            .GroupBy(log => log.Media.MediaType)
            .Select(group => new
            {
                Type = group.Key,
                Count = group.Select(log => log.MediaId).Distinct().Count()
            })
            .ToDictionaryAsync(
                group => group.Type,
                group => group.Count,
                cancellationToken);

        return new LibraryCounts(counts.GetValueOrDefault(MediaType.Movie),
            counts.GetValueOrDefault(MediaType.TVShow), counts.GetValueOrDefault(MediaType.Book), counts.GetValueOrDefault(MediaType.Game));
    }

    public async Task<LibraryPage> GetPage(
        Guid userId, string type, int page, string? sort, CancellationToken cancellationToken)
    {
        if (page is < 1 or > 10000)
            throw new InvalidRequestException(
                "Page must be between 1 and 10000.");

        var items = await GetLogItems(userId, type, sort, (page - 1) * PageSize, PageSize + 1, cancellationToken);
        return new LibraryPage(items.Take(PageSize).ToList(), page, items.Count > PageSize);
    }

    public async Task<LibraryPreviews> GetPreviews(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return new LibraryPreviews(
            await GetItems(userId, MediaConstants.MEDIA_TYPE_MOVIE, 0, PreviewSize, cancellationToken),
            await GetItems(userId, MediaConstants.MEDIA_TYPE_TV, 0, PreviewSize, cancellationToken),
            await GetItems(userId, MediaConstants.MEDIA_TYPE_BOOK, 0, PreviewSize, cancellationToken),
            await GetItems(userId, MediaConstants.MEDIA_TYPE_GAME, 0, PreviewSize, cancellationToken));
    }

    private async Task<List<MediaLookupResult>> GetLogItems(
        Guid userId, string type, string? sort, int offset, int limit, CancellationToken cancellationToken)
    {
        var savedItems =
            from media in MediaForType(type)
            join log in LatestLogs(userId) on media.MediaId equals log.MediaId
            select new { Media = media, log.Date };

        var orderedItems = sort switch
        {
            null or "recently-saved" => savedItems.OrderByDescending(item => item.Date),
            "oldest-saved" => savedItems.OrderBy(item => item.Date),
            "title-asc" => savedItems.OrderBy(item => item.Media.Title.ToLower()),
            _ => throw new InvalidRequestException("Choose recently-saved, oldest-saved or title-asc.")
        };

        var items = await orderedItems
            .ThenBy(item => item.Media.MediaId)
            .Skip(offset)
            .Take(limit)
            .Select(item => new LibraryLogData(
                item.Media.MediaId, item.Media.ExternalId, item.Media.Title, item.Media.ReleaseDate,
                item.Media.Description, item.Media.PosterUrl, item.Date))
            .ToListAsync(cancellationToken);

        var mediaIds = items.Select(item => item.MediaId).ToArray();

        var reviews = await db.Reviews.Where(review => review.UserId == userId && mediaIds.Contains(review.MediaId))
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.ReviewId)
            .Select(review => new LibraryReview(review.MediaId, review.Rating, review.Body, review.CreatedAt))
            .ToListAsync(cancellationToken);
        var latestReviews = reviews.GroupBy(review => review.MediaId)
            .ToDictionary(group => group.Key, group => group.First());

        return items.Select(item =>
        {
            latestReviews.TryGetValue(item.MediaId, out var review);
            return new MediaLookupResult(
                item.ExternalId,
                item.Title,
                item.ReleaseDate,
                item.Description,
                item.PosterUrl,
                type,
                item.LoggedDate,
                review is null ? null : new MediaReview(review.Body, review.Rating))
            {
                Saved = true
            };
        }).ToList();
    }

    private Task<List<MediaSearchResult>> GetItems(
        Guid userId, string type, int offset, int limit, CancellationToken cancellationToken)
    {
        return (
            from media in MediaForType(type)
            join log in LatestLogs(userId) on media.MediaId equals log.MediaId
            orderby log.Date descending, media.MediaId
            select new MediaSearchResult(
                media.ExternalId,
                type,
                media.Title,
                media.ReleaseDate,
                media.PosterUrl))
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<LatestLog> LatestLogs(Guid userId) =>
        db.UserMediaLogs
            .Where(log => log.UserId == userId)
            .GroupBy(log => log.MediaId)
            .Select(group => new LatestLog { MediaId = group.Key, Date = group.Max(log => log.LoggedAt) });

    public async Task<LibrarySavedStatus> GetSavedStatus(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        externalId = NormalizeId(type, externalId);
        return new LibrarySavedStatus(await LogsForItem(type, externalId)
            .AnyAsync(log => log.UserId == userId, cancellationToken));
    }

    public Task<bool> IsSavedBy(
        string clerkId,
        string type,
        string externalId,
        CancellationToken cancellationToken)
    {
        return LogsForItem(type, NormalizeId(type, externalId))
            .AnyAsync(
                log => log.User.ClerkId == clerkId,
                cancellationToken);
    }

public async Task<LibrarySavedStatus> SetSavedStatus(
        Guid userId, string type, string externalId, bool saved, CancellationToken cancellationToken)
    {
        externalId = NormalizeId(type, externalId);
        var matchingMedia = MediaForType(type).Where(media => media.ExternalId == externalId);
        MediaLookupResult? details = null;
        string[]? movieGenres = null;

        if (saved)
        {
            var existing = await matchingMedia.SingleOrDefaultAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(existing?.PosterUrl))
            {
                try
                {
                    details = await lookup.LookupAsync(type, externalId, cancellationToken);
                }
                catch (ApiException) when (existing is not null)
                {
                    // An unavailable cover should not prevent saving media already in the catalog.
                }
            }
            
            // Use genres supplied by the existing provider lookup.
            if (details is MovieLookupResult movieDetails)
            {
                movieGenres = movieDetails.Genres;
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Serialize writes for this provider ID, including concurrent first saves by different users.
        var lockKey = $"library:{type}:{externalId}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);

        var logs = LogsForItem(type, externalId).Where(log => log.UserId == userId);
        if (!saved)
        {
            await logs.ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            var mediaId = await matchingMedia.Select(media => (Guid?)media.MediaId)
                .SingleOrDefaultAsync(cancellationToken);
            if (mediaId is null)
            {
                var media = CreateMedia(details ?? throw new InvalidOperationException("Media details are missing."), externalId, movieGenres);
                db.Media.Add(media);
                mediaId = media.MediaId;
            }
            else if (details?.PosterUrl is { } posterUrl && !string.IsNullOrWhiteSpace(posterUrl))
            {
                await db.Media
                    .Where(media => media.MediaId == mediaId && string.IsNullOrWhiteSpace(media.PosterUrl))
                    .ExecuteUpdateAsync(update => update.SetProperty(media => media.PosterUrl, posterUrl), cancellationToken);
            }

            if (!await logs.AnyAsync(cancellationToken))
            {
                db.UserMediaLogs.Add(new UserMediaLog
                {
                    LogId = Guid.NewGuid(),
                    UserId = userId,
                    MediaId = mediaId.Value,
                    LoggedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new LibrarySavedStatus(saved);
    }

    private IQueryable<UserMediaLog> LogsForItem(
        string type,
        string externalId)
    {
        var mediaIds = MediaForType(type)
            .Where(media => media.ExternalId == externalId)
            .Select(media => media.MediaId);

        return db.UserMediaLogs
            .Where(log => mediaIds.Contains(log.MediaId));
    }

    private IQueryable<LibraryMedia> MediaForType(
        string type) => type switch
    {
        MediaConstants.MEDIA_TYPE_MOVIE => db.Movies.Where(movie => movie.Media.MediaType == MediaType.Movie)
            .Select(movie => new LibraryMedia
            {
                MediaId = movie.MediaId,
                ExternalId = movie.TmdbMovieId.ToString(),
                Title = movie.Media.Title,
                ReleaseDate = movie.Media.ReleaseDate,
                PosterUrl = movie.Media.PosterUrl
            }),
        MediaConstants.MEDIA_TYPE_TV => db.TvShows.Where(tv => tv.Media.MediaType == MediaType.TVShow)
            .Select(tv => new LibraryMedia
            {
                MediaId = tv.MediaId,
                ExternalId = tv.TmdbTvId.ToString(),
                Title = tv.Media.Title,
                ReleaseDate = tv.Media.ReleaseDate,
                PosterUrl = tv.Media.PosterUrl
            }),
        MediaConstants.MEDIA_TYPE_BOOK => db.Books.Where(book => book.Media.MediaType == MediaType.Book)
            .Select(book => new LibraryMedia
            {
                MediaId = book.MediaId,
                ExternalId = book.GoogleBooksId,
                Title = book.Media.Title,
                ReleaseDate = book.Media.ReleaseDate,
                PosterUrl = book.Media.PosterUrl
            }),
        MediaConstants.MEDIA_TYPE_GAME => db.Games.Where(game => game.Media.MediaType == MediaType.Game)
            .Select(game => new LibraryMedia
            {
                MediaId = game.MediaId,
                ExternalId = game.IgdbGameId.ToString(),
                Title = game.Media.Title,
                ReleaseDate = game.Media.ReleaseDate,
                PosterUrl = game.Media.PosterUrl
            }),
        _ => throw new InvalidRequestException("Choose movie, tv, book or game.")
    };

    private static string NormalizeId(
        string type,
        string externalId)
    {
        var id = externalId.Trim();

        return type switch
        {
            MediaConstants.MEDIA_TYPE_BOOK when id.Length > 0 => id,
            MediaConstants.MEDIA_TYPE_MOVIE or MediaConstants.MEDIA_TYPE_TV or MediaConstants.MEDIA_TYPE_GAME
                when int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
                => number.ToString(CultureInfo.InvariantCulture),
            _ => throw new InvalidRequestException("Provide a valid movie, tv, book or game ID.")
        };
    }

    private static Media CreateMedia(
        MediaLookupResult details,
        string externalId,
        string[]? movieGenres)
    {
        var media = new Media
        {
            MediaId = Guid.NewGuid(),
            Title = details.Title,
            ReleaseDate = details.ReleaseDate,
            Description = details.Description,
            PosterUrl = details.PosterUrl
        };

        switch (details)
        {
            case MovieLookupResult movie:
                media.MediaType = MediaType.Movie;
                media.Movie = new Movie
                {
                    TmdbMovieId = int.Parse(
                        externalId,
                        CultureInfo.InvariantCulture),
                    RuntimeMinutes = movie.Runtime,
                    Genres = movieGenres
                };
                break;

            case TvLookupResult tv:
                media.MediaType = MediaType.TVShow;
                media.TvShow = new TvShow
                {
                    TmdbTvId = int.Parse(
                        externalId,
                        CultureInfo.InvariantCulture),
                    NumberOfSeasons = tv.NumberOfSeasons
                };
                break;

            case BookLookupResult book:
                media.MediaType = MediaType.Book;
                media.Book = new Book
                {
                    GoogleBooksId = externalId,
                    ISBN = book.ISBN
                };
                break;
            case GameLookupResult:
                media.MediaType = MediaType.Game;
                media.Game = new Game
                {
                    IgdbGameId = int.Parse(externalId, CultureInfo.InvariantCulture)
                };
                break;
            default:
                throw new InvalidOperationException(
                    "Unsupported media details.");
        }

        return media;
    }

    private sealed class LibraryMedia
    {
        public Guid MediaId { get; init; }
        public required string ExternalId { get; init; }
        public required string Title { get; init; }
        public DateOnly? ReleaseDate { get; init; }
        public string? PosterUrl { get; init; }
        public string? Description { get; init; }
    }

    private sealed class LatestLog
    {
        public Guid MediaId { get; init; }
        public DateTime Date { get; init; }
    }

    private sealed record LibraryLogData(
        Guid MediaId,
        string ExternalId,
        string Title,
        DateOnly? ReleaseDate,
        string? Description,
        string? PosterUrl,
        DateTime LoggedDate);

    private sealed record LibraryReview(Guid MediaId, int Rating, string? Body, DateTime CreatedAt);
}
