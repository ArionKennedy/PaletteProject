using System.Globalization;
using Backend.Constants;
using Backend.Shared.Errors;
using Backend.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Palette.Api.Data;
using Palette.Api.Models;

namespace Backend.Features.Reviews;

public sealed class ReviewService(PaletteDbContext db)
{
    public async Task<MediaReview?> GetReview(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);

        return await db.Reviews.AsNoTracking()
            .Where(review => review.UserId == userId && review.MediaId == mediaId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.ReviewId)
            .Select(review => new MediaReview(review.Body, review.Rating))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<MediaReview> SaveReview(
        Guid userId, string type, string externalId, MediaReview request, CancellationToken cancellationToken)
    {
        var rating = ValidateRating(request.Rating);
        var body = string.IsNullOrWhiteSpace(request.Body) ? null : request.Body.Trim();
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is null)
        {
            var inLibrary = await db.UserMediaLogs
                .AnyAsync(log => log.UserId == userId && log.MediaId == mediaId, cancellationToken);

            if (!inLibrary)
            {
                throw new MediaNotInLibraryException(type);
            }

            review = new Review
            {
                ReviewId = Guid.NewGuid(),
                UserId = userId,
                MediaId = mediaId,
                Rating = rating,
                Body = body,
                CreatedAt = DateTime.UtcNow
            };
            try
            {
                db.Reviews.Add(review);
                await db.SaveChangesAsync(cancellationToken);
                return new MediaReview(review.Body, review.Rating);
            }
            catch (DbUpdateException exception) when (IsReviewUniqueViolation(exception))
            {
                db.Entry(review!).State = EntityState.Detached;

                review = await FindReview(userId, mediaId, cancellationToken);
                if (review is null)
                {
                    throw;
                }
                review.Rating = rating;
                review.Body = body;
            }
        }
        else
        {
            review.Rating = rating;
            review.Body = body;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new MediaReview(review.Body, review.Rating);
    }

    public async Task DeleteReview(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is not null)
        {
            db.Reviews.Remove(review);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static bool IsReviewUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_REVIEWS_UserId_MediaId"
        };

    private Task<Review?> FindReview(Guid userId, Guid mediaId, CancellationToken cancellationToken) =>
        db.Reviews
            .Where(review => review.UserId == userId && review.MediaId == mediaId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.ReviewId)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Guid> GetExistingMediaId(string type, string externalId, CancellationToken cancellationToken)
    {
        var id = externalId.Trim();
        Guid? mediaId = type switch
        {
            MediaConstants.MEDIA_TYPE_MOVIE when TryParseNumber(id, out var movieId) =>
                await db.Movies.Where(movie => movie.TmdbMovieId == movieId)
                    .Select(movie => (Guid?)movie.MediaId)
                    .FirstOrDefaultAsync(cancellationToken),
            MediaConstants.MEDIA_TYPE_TV when TryParseNumber(id, out var tvId) =>
                await db.TvShows.Where(tv => tv.TmdbTvId == tvId)
                    .Select(tv => (Guid?)tv.MediaId)
                    .FirstOrDefaultAsync(cancellationToken),
            MediaConstants.MEDIA_TYPE_BOOK when id.Length > 0 =>
                await db.Books.Where(book => book.GoogleBooksId == id)
                    .Select(book => (Guid?)book.MediaId)
                    .FirstOrDefaultAsync(cancellationToken),
            MediaConstants.MEDIA_TYPE_GAME when TryParseNumber(id, out var gameId) =>
                await db.Games.Where(game => game.IgdbGameId == gameId)
                    .Select(game => (Guid?)game.MediaId)
                    .FirstOrDefaultAsync(cancellationToken),
            _ => throw new InvalidRequestException("Provide a valid movie, tv, book, or game ID.")
        };

        return mediaId ?? throw new MediaNotFoundException(type, id);
    }

    private static bool TryParseNumber(string id, out int number) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;

    private static int ValidateRating(int rating)
    {
        if (rating is < 1 or > 5)
            throw new InvalidRequestException("Rating must be between 1 and 5.");

        return rating;
    }
}
