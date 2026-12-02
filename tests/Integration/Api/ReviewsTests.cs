using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Backend.Shared.Models;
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
    public async Task ReviewEndpointStoresRatingAndBodyForTheCurrentUser()
    {
        using var viewer = await NewUserClient();
        var (externalId, _) = await SeedMedia("book", viewer.UserId);
        var reviewPath = $"/api/me/reviews/book/{externalId}";

        using (var response = await viewer.Client.GetAsync(reviewPath))
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("  Good book  ", 4)))
        {
            response.EnsureSuccessStatusCode();
            var saved = await response.Content.ReadFromJsonAsync<MediaReview>();
            Assert.Equal(4, saved!.Rating);
            Assert.Equal("Good book", saved.Body);
        }

        var review = await viewer.Client.GetFromJsonAsync<MediaReview>(reviewPath);
        Assert.Equal(4, review!.Rating);
        Assert.Equal("Good book", review.Body);

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview(null, 2)))
        {
            response.EnsureSuccessStatusCode();
        }

        Assert.Null((await viewer.Client.GetFromJsonAsync<MediaReview>(reviewPath))!.Body);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
            Assert.Equal(1, await db.Reviews.CountAsync(review => review.User.ClerkId == viewer.UserId));
        }

        using (var response = await viewer.Client.DeleteAsync(reviewPath))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using (var response = await viewer.Client.GetAsync(reviewPath))
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }

    [Fact]
    public async Task EndpointsRejectAnonymousInvalidAndUnknownMediaRequests()
    {
        using var viewer = await NewUserClient();
        var (externalId, _) = await SeedMedia("book", viewer.UserId);
        var reviewPath = $"/api/me/reviews/book/{externalId}";
        using var anonymous = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(reviewPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(reviewPath, new MediaReview("bad", 3))).StatusCode);

        var missingId = $"missing-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NotFound,
            (await viewer.Client.GetAsync($"/api/me/reviews/book/{missingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await viewer.Client.PostAsJsonAsync($"/api/me/reviews/book/{missingId}", new MediaReview("bad", 3))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("bad", 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("bad", 6))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await viewer.Client.GetAsync("/api/me/reviews/music/1")).StatusCode);
    }

    [Theory]
    [InlineData("movie")]
    [InlineData("tv")]
    [InlineData("book")]
    [InlineData("game")]
    public async Task ReviewEndpointResolvesEachSupportedMediaType(string type)
    {
        using var viewer = await NewUserClient();
        var (externalId, _) = await SeedMedia(type, viewer.UserId);
        var reviewPath = $"/api/me/reviews/{type}/{externalId}";

        using var response = await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("Typed review", 4));
        response.EnsureSuccessStatusCode();

        var saved = await response.Content.ReadFromJsonAsync<MediaReview>();
        Assert.Equal(4, saved!.Rating);
        Assert.Equal("Typed review", saved.Body);
        Assert.Equal(4, (await viewer.Client.GetFromJsonAsync<MediaReview>(reviewPath))!.Rating);
    }

    [Fact]
    public async Task ExistingReviewCanBeUpdatedAfterRemovalFromLibrary()
    {
        using var viewer = await NewUserClient();
        var (externalId, mediaId) = await SeedMedia("book", viewer.UserId);
        var reviewPath = $"/api/me/reviews/book/{externalId}";

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("Original", 3)))
        {
            response.EnsureSuccessStatusCode();
        }

        await RemoveLibraryLog(viewer.UserId, mediaId);

        using (var response = await viewer.Client.PostAsJsonAsync(reviewPath, new MediaReview("Updated", 5)))
        {
            response.EnsureSuccessStatusCode();
        }

        var saved = await viewer.Client.GetFromJsonAsync<MediaReview>(reviewPath);
        Assert.Equal(5, saved!.Rating);
        Assert.Equal("Updated", saved.Body);
    }

    [Fact]
    public async Task ReviewRequiresTheMediaToBeInTheCurrentUsersLibrary()
    {
        using var owner = await NewUserClient();
        var (externalId, mediaId) = await SeedMedia("book", owner.UserId);
        using var other = await NewUserClient();
        var reviewPath = $"/api/me/reviews/book/{externalId}";

        using (var response = await other.Client.PostAsJsonAsync(reviewPath, new MediaReview("Not saved", 3)))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadAsStringAsync();
        }

        await AddLibraryLog(other.UserId, mediaId);

        using (var response = await other.Client.PostAsJsonAsync(reviewPath, new MediaReview("Saved", 3)))
        {
            response.EnsureSuccessStatusCode();
        }

        var saved = await other.Client.GetFromJsonAsync<MediaReview>(reviewPath);
        Assert.Equal(3, saved!.Rating);
        Assert.Equal("Saved", saved.Body);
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

    private async Task<(string ExternalId, Guid MediaId)> SeedMedia(string type, string clerkId)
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
            case "game":
                var gameId = Random.Shared.Next(1_000_000, int.MaxValue);
                externalId = gameId.ToString(CultureInfo.InvariantCulture);
                media.MediaType = MediaType.Game;
                media.Game = new Game { IgdbGameId = gameId };
                break;
            default:
                externalId = $"review-book-{Guid.NewGuid():N}";
                media.MediaType = MediaType.Book;
                media.Book = new Book { GoogleBooksId = externalId };
                break;
        }

        db.Media.Add(media);

        var user = await db.Users.SingleAsync(user => user.ClerkId == clerkId);
        db.UserMediaLogs.Add(new UserMediaLog
        {
            LogId = Guid.NewGuid(),
            UserId = user.UserId,
            MediaId = mediaId,
            LoggedAt = DateTime.UtcNow,
        });

        await db.SaveChangesAsync();
        return (externalId, mediaId);
    }

    private async Task RemoveLibraryLog(string clerkId, Guid mediaId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        await db.UserMediaLogs
            .Where(log => log.User.ClerkId == clerkId && log.MediaId == mediaId)
            .ExecuteDeleteAsync();
    }

    private async Task AddLibraryLog(string clerkId, Guid mediaId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var user = await db.Users.SingleAsync(user => user.ClerkId == clerkId);
        db.UserMediaLogs.Add(new UserMediaLog
        {
            LogId = Guid.NewGuid(),
            UserId = user.UserId,
            MediaId = mediaId,
            LoggedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private sealed record TestViewer(HttpClient Client, string UserId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }
}
