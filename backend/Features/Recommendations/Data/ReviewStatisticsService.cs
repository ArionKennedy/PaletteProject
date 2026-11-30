using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Data;

public sealed class ReviewStatisticsService
{
    private readonly PaletteDbContext _dbContext;

    public ReviewStatisticsService(PaletteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
    }

    // Retrieves community statistics for movie candidates.
    public async Task<IReadOnlyDictionary<int, (
        int Count,
        long RatingSum)>> GetMovieStatisticsAsync(
            int[] tmdbIds,
            CancellationToken cancellationToken = default)
    {
        var rows = await (
            from review in _dbContext.Reviews
            join movie in _dbContext.Movies
                on review.MediaId equals movie.MediaId
            where tmdbIds.Contains(movie.TmdbMovieId)
                && review.Rating >= 1
                && review.Rating <= 5
            group review by movie.TmdbMovieId into reviews
            select new
            {
                Id = reviews.Key,
                Count = reviews.Count(),
                Sum = reviews.Sum(r => (long)r.Rating)
            }
        ).ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => row.Id,
            row => (row.Count, row.Sum));
    }

    // Retrieves community statistics for TV candidates.
    public async Task<IReadOnlyDictionary<int, (
        int Count,
        long RatingSum)>> GetTvStatisticsAsync(
            int[] tmdbIds,
            CancellationToken cancellationToken = default)
    {
        var rows = await (
            from review in _dbContext.Reviews
            join tv in _dbContext.TvShows
                on review.MediaId equals tv.MediaId
            where tmdbIds.Contains(tv.TmdbTvId)
                && review.Rating >= 1
                && review.Rating <= 5
            group review by tv.TmdbTvId into reviews
            select new
            {
                Id = reviews.Key,
                Count = reviews.Count(),
                Sum = reviews.Sum(r => (long)r.Rating)
            }
        ).ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => row.Id,
            row => (row.Count, row.Sum));
    }

    // Retrieves community statistics for book candidates.
    public async Task<IReadOnlyDictionary<string, (
        int Count,
        long RatingSum)>> GetBookStatisticsAsync(
            string[] googleBooksIds,
            CancellationToken cancellationToken = default)
    {
        var rows = await (
            from review in _dbContext.Reviews
            join book in _dbContext.Books
                on review.MediaId equals book.MediaId
            where book.GoogleBooksId != null
                && googleBooksIds.Contains(book.GoogleBooksId)
                && review.Rating >= 1
                && review.Rating <= 5
            group review by book.GoogleBooksId into reviews
            select new
            {
                Id = reviews.Key,
                Count = reviews.Count(),
                Sum = reviews.Sum(r => (long)r.Rating)
            }
        ).ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => row.Id!,
            row => (row.Count, row.Sum));
    }

    // Retrieves community statistics across all stored media.
    public async Task<CommunityReviewStatistics> GetStatisticsAsync(
        CancellationToken cancellationToken = default)
    {
        var aggregatedReviews = await _dbContext.Reviews
            .AsNoTracking()
            .Where(review =>
                review.Rating >= 1 &&
                review.Rating <= 5)
            .GroupBy(review => review.MediaId)
            .Select(group => new
            {
                MediaId = group.Key,
                ReviewCount = group.Count(),
                RatingSum = group.Sum(
                    review => (long)review.Rating)
            })
            .ToListAsync(cancellationToken);

        var mediaStatistics = aggregatedReviews
            .ToDictionary(
                group => group.MediaId,
                group => new MediaReviewStatistics(
                    group.MediaId,
                    group.ReviewCount,
                    (float)((double)group.RatingSum /
                        group.ReviewCount)));

        long totalReviews = 0;
        long totalRatingSum = 0;

        int maxReviewCount = 0;

        foreach (var group in aggregatedReviews)
        {
            totalReviews += group.ReviewCount;
            totalRatingSum += group.RatingSum;

            maxReviewCount = Math.Max(
                maxReviewCount,
                group.ReviewCount);
        }

        float globalAverageRating = totalReviews == 0
            ? 3f
            : (float)((double)totalRatingSum / totalReviews);

        return new CommunityReviewStatistics(
            new ReadOnlyDictionary<Guid, MediaReviewStatistics>(
                mediaStatistics),
            maxReviewCount,
            globalAverageRating);
    }
}