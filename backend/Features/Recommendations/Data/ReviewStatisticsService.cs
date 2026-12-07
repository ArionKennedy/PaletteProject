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

    public Task<IReadOnlyDictionary<int, (int Count, long RatingSum)>>
        GetMovieStatisticsAsync(
            int[] tmdbIds,
            CancellationToken cancellationToken = default)
    {
        return GetProviderStatisticsAsync(
            from review in _dbContext.Reviews
            join movie in _dbContext.Movies
                on review.MediaId equals movie.MediaId
            where tmdbIds.Contains(movie.TmdbMovieId)
            select new ProviderRating<int>
            {
                Id = movie.TmdbMovieId,
                Rating = review.Rating
            },
            cancellationToken);
    }

    public Task<IReadOnlyDictionary<int, (int Count, long RatingSum)>>
        GetTvStatisticsAsync(
            int[] tmdbIds,
            CancellationToken cancellationToken = default)
    {
        return GetProviderStatisticsAsync(
            from review in _dbContext.Reviews
            join tv in _dbContext.TvShows
                on review.MediaId equals tv.MediaId
            where tmdbIds.Contains(tv.TmdbTvId)
            select new ProviderRating<int>
            {
                Id = tv.TmdbTvId,
                Rating = review.Rating
            },
            cancellationToken);
    }

    public Task<IReadOnlyDictionary<string, (int Count, long RatingSum)>>
        GetBookStatisticsAsync(
            string[] googleBooksIds,
            CancellationToken cancellationToken = default)
    {
        return GetProviderStatisticsAsync(
            from review in _dbContext.Reviews
            join book in _dbContext.Books
                on review.MediaId equals book.MediaId
            where book.GoogleBooksId != null &&
                googleBooksIds.Contains(book.GoogleBooksId)
            select new ProviderRating<string>
            {
                Id = book.GoogleBooksId!,
                Rating = review.Rating
            },
            cancellationToken);
    }

    public Task<IReadOnlyDictionary<int, (int Count, long RatingSum)>>
        GetVideoGameStatisticsAsync(
            int[] igdbIds,
            CancellationToken cancellationToken = default)
    {
        return GetProviderStatisticsAsync(
            from review in _dbContext.Reviews
            join game in _dbContext.Games
                on review.MediaId equals game.MediaId
            where igdbIds.Contains(game.IgdbGameId)
            select new ProviderRating<int>
            {
                Id = game.IgdbGameId,
                Rating = review.Rating
            },
            cancellationToken);
    }

    private static async Task<
        IReadOnlyDictionary<TId, (int Count, long RatingSum)>>
        GetProviderStatisticsAsync<TId>(
            IQueryable<ProviderRating<TId>> ratings,
            CancellationToken cancellationToken)
        where TId : notnull
    {
        var rows = await ratings
            .Where(rating => rating.Rating >= 1 &&
                rating.Rating <= 5)
            .GroupBy(rating => rating.Id)
            .Select(group => new
            {
                Id = group.Key,
                Count = group.Count(),
                RatingSum = group.Sum(rating => (long)rating.Rating)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => row.Id,
            row => (row.Count, row.RatingSum));
    }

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

        var mediaStatistics = aggregatedReviews.ToDictionary(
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

    private sealed class ProviderRating<TId>
        where TId : notnull
    {
        public required TId Id { get; init; }
        public int Rating { get; init; }
    }
}