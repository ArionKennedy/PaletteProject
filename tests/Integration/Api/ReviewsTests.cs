using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Backend.Features.Reviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.Models;
using Palette.Tests.Infrastructure;
using Xunit;

namespace Palette.Tests.Integration.Api;

[Collection("Postgres Integration Tests")]
public sealed class ReviewsTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<PaletteDbContext> factory;
    private readonly List<string> identities = [];
    private readonly List<Guid> mediaIds = [];

    public ReviewsTests(PostgresFixture fixture)
    {
        factory = new PaletteApplicationFactory(fixture.ConnectionString);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        try
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
            await db.Users.Where(user => identities.Contains(user.ClerkId)).ExecuteDeleteAsync();
            await db.Media.Where(media => mediaIds.Contains(media.MediaId)).ExecuteDeleteAsync();
        }
        finally { await factory.DisposeAsync(); }
    }

    [Fact]
    public async Task ReviewAndRatingEndpointsShareOneRecordPerUserAndMedia()
    {
        using var viewer = await NewUserClient();
        var externalId = await SeedMedia("book");
        var reviewPath = $"/api/me/reviews/book/{externalId}";
        var ratingPath = $"/api/me/ratings/book/{externalId}";

        Assert.Equal(new ReviewState(null, null, null),
            await viewer.Client.GetFromJsonAsync<ReviewState>(reviewPath));
        Assert.Equal(new RatingState(null),
            await viewer.Client.GetFromJsonAsync<RatingState>(ratingPath));

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new ReviewRequest(4, "  Good book  ")))
        {
            response.EnsureSuccessStatusCode();
            var saved = await response.Content.ReadFromJsonAsync<ReviewState>();
            Assert.Equal(4, saved!.Rating);
            Assert.Equal("Good book", saved.Body);
            Assert.NotNull(saved.CreatedAt);
        }

        using (var response = await viewer.Client.PostAsJsonAsync(ratingPath, new RatingRequest(5)))
        {
            response.EnsureSuccessStatusCode();
            Assert.Equal(new RatingState(5), await response.Content.ReadFromJsonAsync<RatingState>());
        }

        var review = await viewer.Client.GetFromJsonAsync<ReviewState>(reviewPath);
        Assert.Equal(5, review!.Rating);
        Assert.Equal("Good book", review.Body);

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new ReviewRequest(2, null)))
        {
            response.EnsureSuccessStatusCode();
        }

        Assert.Equal(new RatingState(2), await viewer.Client.GetFromJsonAsync<RatingState>(ratingPath));
        Assert.Null((await viewer.Client.GetFromJsonAsync<ReviewState>(reviewPath))!.Body);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
            Assert.Equal(1, await db.Reviews.CountAsync(review => review.User.ClerkId == viewer.UserId));
        }

        using (var response = await viewer.Client.DeleteAsync(reviewPath))
        {
            response.EnsureSuccessStatusCode();
            Assert.Equal(new ReviewState(null, null, null),
                await response.Content.ReadFromJsonAsync<ReviewState>());
        }

        Assert.Equal(new RatingState(null), await viewer.Client.GetFromJsonAsync<RatingState>(ratingPath));

        using (var response = await viewer.Client.PostAsJsonAsync(ratingPath, new RatingRequest(3)))
        {
            response.EnsureSuccessStatusCode();
        }

        using (var response = await viewer.Client.DeleteAsync(ratingPath))
        {
            response.EnsureSuccessStatusCode();
            Assert.Equal(new RatingState(null), await response.Content.ReadFromJsonAsync<RatingState>());
        }

        Assert.Equal(new ReviewState(null, null, null),
            await viewer.Client.GetFromJsonAsync<ReviewState>(reviewPath));
    }

    [Fact]
    public async Task EndpointsRejectAnonymousInvalidAndUnknownMediaRequests()
    {
        using var viewer = await NewUserClient();
        var externalId = await SeedMedia("book");
        var reviewPath = $"/api/me/reviews/book/{externalId}";
        var ratingPath = $"/api/me/ratings/book/{externalId}";
        using var anonymous = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(reviewPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(ratingPath, new RatingRequest(3))).StatusCode);

        var missingId = $"missing-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NotFound,
            (await viewer.Client.GetAsync($"/api/me/reviews/book/{missingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await viewer.Client.PostAsJsonAsync($"/api/me/ratings/book/{missingId}", new RatingRequest(3))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.PostAsJsonAsync(reviewPath, new ReviewRequest(0, "bad"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.PostAsJsonAsync(ratingPath, new RatingRequest(6))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.GetAsync("/api/me/reviews/game/1")).StatusCode);
    }

    [Theory]
    [InlineData("movie")]
    [InlineData("tv")]
    [InlineData("book")]
    public async Task ReviewEndpointsResolveEachSupportedMediaType(string type)
    {
        using var viewer = await NewUserClient();
        var externalId = await SeedMedia(type);
        var reviewPath = $"/api/me/reviews/{type}/{externalId}";
        var ratingPath = $"/api/me/ratings/{type}/{externalId}";

        using var response = await viewer.Client.PostAsJsonAsync(reviewPath, new ReviewRequest(4, "Typed review"));
        response.EnsureSuccessStatusCode();

        var saved = await response.Content.ReadFromJsonAsync<ReviewState>();
        Assert.Equal(4, saved!.Rating);
        Assert.Equal("Typed review", saved.Body);
        Assert.Equal(4, (await viewer.Client.GetFromJsonAsync<RatingState>(ratingPath))!.Rating);
    }

    private async Task<TestViewer> NewUserClient()
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var subject = $"review-{Guid.NewGuid():N}";
        identities.Add(subject);
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.UserHeader, subject);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        db.Users.Add(new User
        {
            UserId = Guid.NewGuid(), ClerkId = subject, Username = "Test reviewer",
            Email = $"{Guid.NewGuid()}@palette.invalid", DateJoined = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return new TestViewer(client, subject);
    }

    private async Task<string> SeedMedia(string type)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var mediaId = Guid.NewGuid();
        mediaIds.Add(mediaId);
        var media = new Media { MediaId = mediaId, Title = $"Review {type}" };
        string externalId;

        switch (type)
        {
            case "movie":
                var movieId = Random.Shared.Next(1_000_000, int.MaxValue);
                externalId = movieId.ToString(CultureInfo.InvariantCulture);
                media.MediaType = MediaType.Movie;
                media.Movie = new Movie { TmdbMovieId = movieId };
                break;
            case "tv":
                var tvId = Random.Shared.Next(1_000_000, int.MaxValue);
                externalId = tvId.ToString(CultureInfo.InvariantCulture);
                media.MediaType = MediaType.TVShow;
                media.TvShow = new TvShow { TmdbTvId = tvId };
                break;
            default:
                externalId = $"review-book-{Guid.NewGuid():N}";
                media.MediaType = MediaType.Book;
                media.Book = new Book { GoogleBooksId = externalId };
                break;
        }

        db.Media.Add(media);
        await db.SaveChangesAsync();
        return externalId;
    }

    private sealed record TestViewer(HttpClient Client, string UserId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }
}
