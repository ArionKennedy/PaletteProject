using System.Globalization;
using Backend.Constants;
using Backend.Shared.Errors;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;
using Palette.Api.Models;

namespace Backend.Features.Reviews;

public sealed record ReviewState(int? Rating, string? Body, DateTime? CreatedAt);
public sealed record RatingState(int? Rating);
public sealed record ReviewRequest(int Rating, string? Body);
public sealed record RatingRequest(int Rating);

public sealed class ReviewService(PaletteDbContext db)
{
    public async Task<ReviewState> GetReview(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);

        var review = await db.Reviews.AsNoTracking()
            .Where(review => review.UserId == userId && review.MediaId == mediaId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.ReviewId)
            .Select(review => new ReviewState(review.Rating, review.Body, review.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return review ?? new ReviewState(null, null, null);
    }

    public async Task<ReviewState> SaveReview(
        Guid userId, string type, string externalId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var rating = ValidateRating(request.Rating);
        var body = string.IsNullOrWhiteSpace(request.Body) ? null : request.Body.Trim();
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is null)
        {
            review = new Review
            {
                ReviewId = Guid.NewGuid(),
                UserId = userId,
                MediaId = mediaId,
                Rating = rating,
                Body = body,
                CreatedAt = DateTime.UtcNow
            };
            db.Reviews.Add(review);
        }
        else
        {
            review.Rating = rating;
            review.Body = body;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new ReviewState(review.Rating, review.Body, review.CreatedAt);
    }

    public async Task<RatingState> GetRating(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var rating = await db.Reviews.AsNoTracking()
            .Where(review => review.UserId == userId && review.MediaId == mediaId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.ReviewId)
            .Select(review => (int?)review.Rating)
            .FirstOrDefaultAsync(cancellationToken);

        return new RatingState(rating);
    }

    public async Task<RatingState> SaveRating(
        Guid userId, string type, string externalId, RatingRequest request, CancellationToken cancellationToken)
    {
        var rating = ValidateRating(request.Rating);
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is null)
        {
            review = new Review
            {
                ReviewId = Guid.NewGuid(),
                UserId = userId,
                MediaId = mediaId,
                Rating = rating,
                Body = null,
                CreatedAt = DateTime.UtcNow
            };
            db.Reviews.Add(review);
        }
        else
        {
            review.Rating = rating;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new RatingState(review.Rating);
    }

    public async Task<ReviewState> DeleteReview(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is not null)
        {
            db.Reviews.Remove(review);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new ReviewState(null, null, null);
    }

    public async Task<RatingState> DeleteRating(
        Guid userId, string type, string externalId, CancellationToken cancellationToken)
    {
        var mediaId = await GetExistingMediaId(type, externalId, cancellationToken);
        var review = await FindReview(userId, mediaId, cancellationToken);

        if (review is not null)
        {
            db.Reviews.Remove(review);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new RatingState(null);
    }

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
            _ => throw new InvalidRequestException("Provide a valid movie, tv, or book ID.")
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
