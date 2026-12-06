using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Providers;
using Backend.Shared.Errors;
using Backend.Shared.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.Logging;
using Palette.Api.Models;
using Palette.Tests.Infrastructure;
using Palette.Tests.TestDoubles;
using Xunit;

namespace Palette.Tests.Integration.Api;

[Collection("Postgres Integration Tests")]
public sealed class LibraryTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<PaletteDbContext> factory;
    private readonly List<string> identities = [];
    private readonly List<Guid> mediaIds = [];
    private const string CoverUrl = "https://covers.example.test/library.jpg";
    private const string UnavailableVolumePrefix = "unavailable-volume-";
    private int providerFailures;

    public LibraryTests(PostgresFixture fixture)
    {
        factory = new PaletteApplicationFactory(fixture.ConnectionString).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IMediaProvider>();
                foreach (var type in new[] { "movie", "tv", "book", "game" })
                {
                    services.AddScoped<IMediaProvider>(_ => new StubMediaProvider(type)
                    {
                        LookupHandler = (id, _) =>
                        {
                            if (type == "book" && id.StartsWith(UnavailableVolumePrefix, StringComparison.Ordinal))
                            {
                                Interlocked.Increment(ref providerFailures);
                                throw new ProviderUnavailableException("Google Books",
                                    new HttpRequestException("Simulated provider outage"));
                            }

                            return Task.FromResult<MediaLookupResult>(type switch
                            {
                                "movie" => new MovieLookupResult(id, "Library Movie", null, null, CoverUrl, 120),
                                "tv" => new TvLookupResult(id, "Library Series", null, null, CoverUrl, 2),
                                "game" => new GameLookupResult(id, "Library Game", null, null, CoverUrl),
                                _ => new BookLookupResult(id, "Library Book", null, null, CoverUrl, null)
                            });
                        }
                    });
                }
            }));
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

    private async Task<TestViewer> NewUserClient()
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var subject = $"logging-{Guid.NewGuid():N}";
        identities.Add(subject);
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.UserHeader, subject);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        db.Users.Add(new User
        {
            UserId = Guid.NewGuid(),
            ClerkId = subject,
            Username = "Test viewer",
            Email = $"{Guid.NewGuid()}@palette.invalid",
            DateJoined = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return new TestViewer(client, subject);
    }

    [Theory]
    [InlineData("movie", "004321", "4321")]
    [InlineData("tv", "4321", "4321")]
    [InlineData("book", "library-test-volume", "library-test-volume")]
    [InlineData("game", "001942", "1942")]
    public async Task LibraryAddAndRemoveAreIdempotentAndScopedToTheCurrentUser(
        string type, string inputId, string externalId)
    {
        using var first = await NewUserClient();
        using var second = await NewUserClient();
        var path = $"/api/me/library/{type}/{inputId}";
        using var anonymous = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync(path, null)).StatusCode);
        Assert.False((await first.Client.GetFromJsonAsync<LibrarySavedStatus>(path))!.Saved);

        using var unsaved = await ReadDetails(first, type, inputId);
        Assert.False(unsaved.RootElement.GetProperty("saved").GetBoolean());

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var adds = await Task.WhenAll(first.Client.PutAsync(path, null), first.Client.PutAsync(path, null),
            second.Client.PutAsync(path, null));
        foreach (var response in adds)
        {
            using var ownedResponse = response;
            response.EnsureSuccessStatusCode();
            Assert.True((await response.Content.ReadFromJsonAsync<LibrarySavedStatus>())!.Saved);
        }

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var title = type switch
        {
            "tv" => "Library Series",
            "movie" => "Library Movie",
            "game" => "Library Game",
            _ => "Library Book"
        };

        var media = await db.Media.SingleAsync(item => item.Title == title);
        mediaIds.Add(media.MediaId);
        Assert.Equal(2, await db.UserMediaLogs.CountAsync(log => log.MediaId == media.MediaId));

        var result = await first.Client.GetFromJsonAsync<LibraryPage>($"/api/me/library/{type}");
        var item = Assert.Single(result!.Items);
        Assert.Equal(type, item.MediaType);
        Assert.Equal(externalId, item.ExternalId);
        Assert.Equal(today, DateOnly.FromDateTime(item.SavedAt!.Value));
        Assert.True((await first.Client.GetFromJsonAsync<LibrarySavedStatus>($"/api/me/library/{type}/{externalId}"))!.Saved);

        using var details = await ReadDetails(first, type, externalId);
        Assert.True(details.RootElement.GetProperty("saved").GetBoolean());
        Assert.Equal(item.Title, details.RootElement.GetProperty("title").GetString());

        var previews = await first.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");
        Assert.NotNull(previews);
        var category = type switch
        {
            "movie" => previews.Movie,
            "tv" => previews.Tv,
            "game" => previews.Game,
            _ => previews.Book
        };
        var preview = Assert.Single(category);
        Assert.Single(previews.Movie.Concat(previews.Tv).Concat(previews.Book).Concat(previews.Game));
        Assert.Equal((item.ExternalId, item.Title, item.ReleaseDate, item.PosterUrl),
            (preview.ExternalId, preview.Title, preview.ReleaseDate, preview.PosterUrl));
        Assert.Equal(CoverUrl, preview.PosterUrl);

        var counts = await first.Client.GetFromJsonAsync<LibraryCounts>("/api/me/library");
        Assert.Equal(new LibraryCounts(
            type == "movie" ? 1 : 0, type == "tv" ? 1 : 0,
            type == "book" ? 1 : 0, type == "game" ? 1 : 0), counts);


        for (var i = 0; i < 2; i++)
        {
            using var removal = await first.Client.DeleteAsync(path);
            removal.EnsureSuccessStatusCode();
            Assert.False((await removal.Content.ReadFromJsonAsync<LibrarySavedStatus>())!.Saved);
        }

        Assert.False((await first.Client.GetFromJsonAsync<LibrarySavedStatus>(path))!.Saved);
        Assert.Empty((await first.Client.GetFromJsonAsync<LibraryPage>($"/api/me/library/{type}"))!.Items);
        var afterRemoval = await first.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");
        Assert.Empty(afterRemoval!.Movie.Concat(afterRemoval.Tv).Concat(afterRemoval.Book).Concat(afterRemoval.Game));
        Assert.True((await second.Client.GetFromJsonAsync<LibrarySavedStatus>(path))!.Saved);
        using var firstDetails = await ReadDetails(first, type, externalId);
        using var secondDetails = await ReadDetails(second, type, externalId);
        Assert.False(firstDetails.RootElement.GetProperty("saved").GetBoolean());
        Assert.True(secondDetails.RootElement.GetProperty("saved").GetBoolean());
        Assert.True(await db.Media.AnyAsync(record => record.MediaId == media.MediaId));
    }

    [Fact]
    public async Task UnknownLibraryTypeReturnsBadRequest()
    {
        using var viewer = await NewUserClient();

        using var response = await viewer.Client.GetAsync("/api/me/library/unregistered");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task SavingAGameWithAMalformedIdReturnsBadRequest(string id)
    {
        using var viewer = await NewUserClient();

        using var response = await viewer.Client.PutAsync($"/api/me/library/game/{id}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("https://covers.example.test/existing.jpg")]
    public async Task SavingAnExistingBookFillsMissingCoversAndPreservesExistingOnes(string? previousCover)
    {
        using var viewer = await NewUserClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var externalId = $"volume-{Guid.NewGuid():N}";
        var mediaId = await SeedExistingBook(db, externalId, previousCover);

        using var response = await viewer.Client.PutAsync($"/api/me/library/book/{externalId}", null);
        response.EnsureSuccessStatusCode();

        var expected = string.IsNullOrWhiteSpace(previousCover) ? CoverUrl : previousCover;
        var storedCover = await db.Media.Where(media => media.MediaId == mediaId)
            .Select(media => media.PosterUrl).SingleAsync();
        var previews = await viewer.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");
        var book = Assert.Single(previews!.Book);
        Assert.Equal(externalId, book.ExternalId);
        Assert.Equal(expected, storedCover);
        Assert.Equal(expected, book.PosterUrl);
    }

    [Fact]
    public async Task SavingAnExistingBookSucceedsWhenItsMissingCoverCannotBeFetched()
    {
        using var viewer = await NewUserClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var externalId = $"{UnavailableVolumePrefix}{Guid.NewGuid():N}";
        var mediaId = await SeedExistingBook(db, externalId, posterUrl: null);

        using var response = await viewer.Client.PutAsync($"/api/me/library/book/{externalId}", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<LibrarySavedStatus>())!.Saved);
        Assert.Equal(1, providerFailures);
        Assert.Single(await db.UserMediaLogs.Where(log =>
            log.MediaId == mediaId && log.User.ClerkId == viewer.UserId).ToListAsync());

        var previews = await viewer.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");
        var book = Assert.Single(previews!.Book);
        Assert.Equal(externalId, book.ExternalId);
        Assert.Null(book.PosterUrl);
    }

    [Fact]
    public async Task LibrarySortsAcrossPagesAndKeepsPreviewsRecentlySaved()
    {
        using var viewer = await NewUserClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var userId = await db.Users.Where(user => user.ClerkId == viewer.UserId)
            .Select(user => user.UserId).SingleAsync();
        var newest = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc);
        const int itemCount = 52;
        var books = new List<(Guid MediaId, string ExternalId, string Title)>();
        for (var i = 0; i < itemCount; i++)
        {
            var mediaId = Guid.NewGuid();
            mediaIds.Add(mediaId);
            var rank = (i * 23) % itemCount;
            var prefix = rank % 2 == 0 ? "Book" : "book";
            var title = $"{prefix} {Math.Min(rank, 49):D2}";
            var externalId = $"preview-book-{mediaId}";
            books.Add((mediaId, externalId, title));
            db.Media.Add(new Media
            {
                MediaId = mediaId,
                Title = title,
                MediaType = MediaType.Book,
                PosterUrl = CoverUrl,
                Book = new Book { GoogleBooksId = externalId }
            });
            db.UserMediaLogs.Add(new UserMediaLog
            {
                UserId = userId,
                MediaId = mediaId,
                LoggedAt = newest.AddDays(-i)
            });
        }
        await db.SaveChangesAsync();

        var orders = new[]
        {
            (Query: "", Books: books.ToArray()),
            (Query: "&sort=recently-saved", Books: books.ToArray()),
            (Query: "&sort=oldest-saved", Books: books.AsEnumerable().Reverse().ToArray()),
            (Query: "&sort=title-asc", Books: books.OrderBy(book => book.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(book => book.MediaId).ToArray()),
        };
        foreach (var order in orders)
        {
            var first = await viewer.Client.GetFromJsonAsync<LibraryPage>($"/api/me/library/book?page=1{order.Query}");
            var second = await viewer.Client.GetFromJsonAsync<LibraryPage>($"/api/me/library/book?page=2{order.Query}");

            Assert.Equal(1, first!.Page);
            Assert.True(first.HasMore);
            Assert.Equal(2, second!.Page);
            Assert.False(second.HasMore);
            var expected = order.Books.Select(book => (book.ExternalId, book.Title)).ToArray();
            Assert.Equal(expected[..50], first.Items.Select(item => (item.ExternalId, item.Title)).ToArray());
            Assert.Equal(expected[50..], second.Items.Select(item => (item.ExternalId, item.Title)).ToArray());
        }

        var previews = await viewer.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");
        Assert.Equal(12, previews!.Book.Count);
        Assert.Equal(books.Take(12).Select(book => (book.ExternalId, book.Title)).ToArray(),
            previews.Book.Select(item => (item.ExternalId, item.Title)).ToArray());
        Assert.All(previews.Book, book => Assert.Equal(CoverUrl, book.PosterUrl));
        Assert.Empty(previews.Movie);
        Assert.Empty(previews.Tv);
    }

    [Fact]
    public async Task UnknownLibrarySortReturnsBadRequest()
    {
        using var viewer = await NewUserClient();
        using var response = await viewer.Client.GetAsync("/api/me/library/book?sort=unknown");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LibraryListAndPreviewsOrderSameDayLogsByTime()
    {
        using var viewer = await NewUserClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaletteDbContext>();
        var userId = await db.Users.Where(user => user.ClerkId == viewer.UserId)
            .Select(user => user.UserId).SingleAsync();
        var morning = new DateTime(2026, 11, 19, 9, 0, 0, DateTimeKind.Utc);
        var evening = morning.AddHours(8);

        // If the time is ignored, the MediaId tie-breaker puts the morning book first.
        var bookIds = new[] { Guid.NewGuid(), Guid.NewGuid() }.Order().ToArray();
        var morningBook = $"same-day-{bookIds[0]:N}";
        var eveningBook = $"same-day-{bookIds[1]:N}";
        foreach (var (mediaId, externalId, loggedAt) in new[]
        {
            (bookIds[0], morningBook, morning),
            (bookIds[1], eveningBook, evening),
        })
        {
            mediaIds.Add(mediaId);
            db.Media.Add(new Media
            {
                MediaId = mediaId,
                Title = externalId,
                MediaType = MediaType.Book,
                Book = new Book { GoogleBooksId = externalId }
            });
            db.UserMediaLogs.Add(new UserMediaLog
            {
                UserId = userId,
                MediaId = mediaId,
                LoggedAt = loggedAt
            });
        }
        await db.SaveChangesAsync();

        var list = await viewer.Client.GetFromJsonAsync<LibraryPage>("/api/me/library/book");
        var previews = await viewer.Client.GetFromJsonAsync<LibraryPreviews>("/api/me/library/previews");

        var expected = new[] { eveningBook, morningBook };
        Assert.Equal(expected, list!.Items.Select(item => item.ExternalId).ToArray());
        Assert.Equal(expected, previews!.Book.Select(item => item.ExternalId).ToArray());
    }

    private async Task<Guid> SeedExistingBook(PaletteDbContext db, string externalId, string? posterUrl)
    {
        var mediaId = Guid.NewGuid();
        mediaIds.Add(mediaId);
        db.Media.Add(new Media
        {
            MediaId = mediaId,
            MediaType = MediaType.Book,
            Title = "Existing library book",
            PosterUrl = posterUrl,
            Book = new Book { GoogleBooksId = externalId }
        });
        await db.SaveChangesAsync();
        return mediaId;
    }

    private static async Task<JsonDocument> ReadDetails(TestViewer viewer, string type, string externalId)
    {
        using var response = await viewer.Client.GetAsync($"/api/lookup/{type}/{externalId}?includeLibrary=true");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonDocument>())!;
    }

    private sealed record TestViewer(HttpClient Client, string UserId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }
}
