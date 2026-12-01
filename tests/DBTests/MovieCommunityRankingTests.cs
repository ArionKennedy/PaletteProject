using System.Net;
using System.Text;
using Backend.Features.Recommendations;
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.MachineLearning.Popularity;
using Palette.Api.Models;

namespace Palette.Tests;

public class MovieCommunityRankingTests
{
    [Fact]
    public async Task ColdStartRanksBeforeLimitUsingWeightedProviderAndLocalMovieVotes()
    {
        using var db = CreateDatabase();
        var media = new Media { MediaType = MediaType.Movie, Title = "Combined", Movie = new Movie { TmdbMovieId = 22 } };
        db.Media.Add(media);
        db.Reviews.Add(new Review { Media = media, UserId = Guid.NewGuid(), Rating = 5 });
        await db.SaveChangesAsync();

        using var http = Client(uri => uri.Query.Contains("page=2")
            ? """{"results":[{"id":22,"title":"Combined","vote_count":2,"vote_average":6}],"total_pages":2}"""
            : """{"results":[{"id":11,"title":"First","vote_count":1,"vote_average":2}],"total_pages":2}""");
        var result = Assert.Single(await Engine(db, http).RecommendMoviesAsync(Guid.NewGuid(), limit: 1));

        Assert.Equal(22, result.TmdbMovieId);
        Assert.Null(result.ContentScore);
        Assert.Equal(1f, result.PopularityScore);
        // Candidate: (2 * 3 + 5) / 3. Population: (2 * 3 + 5 + 1) / 4.
        Assert.Equal(BayesianRatingScorer.Score(3, 11f / 3, 3f), result.RatingQualityScore, 6);
    }

    [Fact]
    public async Task RuntimeOnlyProfileUsesContentOnPopularCandidatesWithoutDoubleCountingSummaryVotes()
    {
        using var db = CreateDatabase();
        var userId = Guid.NewGuid();
        var watched = new Media { MediaType = MediaType.Movie, Title = "Watched",
            Movie = new Movie { TmdbMovieId = 99, RuntimeMinutes = 90 } };
        db.Media.Add(watched);
        db.Reviews.Add(new Review { Media = watched, UserId = userId, Rating = 5, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        using var http = Client(uri => uri.AbsolutePath.Split('/').Last() switch
        {
            "99" => """{"id":99,"title":"Watched","runtime":90}""",
            "11" => """{"id":11,"title":"Long","runtime":180,"vote_count":4,"vote_average":2}""",
            "22" => """{"id":22,"title":"Match","runtime":90}""",
            "movie" => """{"results":[{"id":11,"title":"Long","vote_count":4,"vote_average":2},{"id":22,"title":"Match","vote_count":4,"vote_average":8}],"total_pages":1}""",
            _ => throw new InvalidOperationException(uri.ToString())
        });
        var results = await Engine(db, http).RecommendMoviesAsync(userId);
        Assert.Equal(new[] { 22, 11 }, results.Select(movie => movie.TmdbMovieId));
        Assert.True(results[0].ContentScore > results[1].ContentScore);
        Assert.Equal(1f, results[0].PopularityScore);
        Assert.Equal(BayesianRatingScorer.Score(4, 4f, 2.5f), results[0].RatingQualityScore, 6);
    }

    private static PaletteDbContext CreateDatabase() => new(new DbContextOptionsBuilder<PaletteDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static RecommendationOrchestrator Engine(
    PaletteDbContext db, HttpClient http)
    {
        var tmdb = new TmdbClient(http);

        var metadata = new MediaMetadataService(
            db, tmdb, new GoogleBooksClient(http));

        var interactions = new UserInteractionService(db);

        return new RecommendationOrchestrator(
            new RecommendationProfileService(interactions, metadata),
            metadata,
            new MovieCandidateDiscoveryService(tmdb),
            new RecommendationCandidateFilterService(db),
            tmdb,
            new ReviewStatisticsService(db));
    }

    private static HttpClient Client(Func<Uri, string> respond) =>
        new(new Transport(respond)) { BaseAddress = new Uri("https://tmdb.test/") };

    private sealed class Transport(Func<Uri, string> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respond(request.RequestUri!), Encoding.UTF8, "application/json")
            });
    }
}
