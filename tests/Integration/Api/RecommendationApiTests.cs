
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Backend.Features.Recommendations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.Models;
using Palette.Tests.Infrastructure;

namespace Palette.Tests.Integration.Api;

[Collection("Postgres Integration Tests")]
public class RecommendationApiTests(PostgresFixture fixture)
{
    [Fact]
    public async Task SelectedMoviePersonalizesOnlyItsUserAndUnknownRuntimeDoesNotBreakRanking()
    {
        var identity = $"recommend-{Guid.NewGuid():N}";
        var other = $"{identity}-other";

        await using var factory = new PaletteApplicationFactory(
            fixture.ConnectionString,
            () => new Transport(uri => uri.AbsolutePath switch
            {
                "/3/movie/100" =>
                    """{"id":100,"title":"Selected","runtime":90,"genres":[{"id":12,"name":"Adventure"}]}""",
                
                "/3/movie/101" =>
                    """{"id":101,"title":"Reviewed","runtime":95,"genres":[{"id":12,"name":"Adventure"}]}""",

                "/3/movie/102" =>
                    """{"id":102,"title":"In collection","runtime":90,"genres":[{"id":12,"name":"Adventure"}]}""",

                "/3/genre/movie/list" =>
                    """{"genres":[{"id":12,"name":"Adventure"}]}""",

                "/3/discover/movie" when uri.Query.Contains("with_genres=12") =>
                    """{"results":[{"id":101,"title":"Reviewed"},{"id":102,"title":"In collection"},{"id":103,"title":"New"}],"total_pages":1}""",

                "/3/movie/103" =>
                    """{"id":103,"title":"New","runtime":0,"genres":[{"id":12,"name":"Adventure"}]}""",

                "/3/discover/movie" =>
                    """{"results":[{"id":101,"title":"Popular"}],"total_pages":1}""",

                _ => throw new InvalidOperationException(
                    $"Unexpected provider request: {uri}")
            }));

        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            TestAuthenticationHandler.UserHeader,
            identity);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<PaletteDbContext>();

        Guid reviewedId = Guid.NewGuid();
        Guid collectedId = Guid.NewGuid();

        try
        {
            // Record the selected movie.
            using var selection = await client.PostAsJsonAsync(
                "/api/recommendations/interactions/selection",
                new
                {
                    mediaType = "movie",
                    externalId = "100"
                });

            Assert.Equal(
                HttpStatusCode.NoContent,
                selection.StatusCode);

            var userId = await db.Users
                .Where(u => u.ClerkId == identity)
                .Select(u => u.UserId)
                .SingleAsync();

            // Create existing media interactions.
            db.Media.AddRange(
                MovieMedia(reviewedId, 101),
                MovieMedia(collectedId, 102));

            db.Reviews.Add(new Review
            {
                UserId = userId,
                MediaId = reviewedId,
                Rating = 1,
                CreatedAt = DateTime.UtcNow
            });

            db.CollectionItems.Add(new CollectionItem
            {
                MediaId = collectedId,
                AddedAt = DateTime.UtcNow,
                Collection = new Collection
                {
                    UserId = userId,
                    Name = "Saved",
                    CreatedAt = DateTime.UtcNow
                }
            });

            await db.SaveChangesAsync();

            // Request personalized recommendations.
            using var response = await client.GetAsync(
                "/api/recommendations/movies");

            var responseBody =
                await response.Content.ReadAsStringAsync();

            Assert.True(
                response.IsSuccessStatusCode,
                $"Personalized recommendation request failed.\n" +
                $"Status: {response.StatusCode}\n" +
                $"Body: {responseBody}");

            var movie = Assert.Single(
                (await response.Content
                    .ReadFromJsonAsync<RecommendedMovie[]>())!);

            Assert.Equal(103, movie.TmdbMovieId);
            Assert.True(movie.ContentScore > 0);

            // Switch to a different user.
            client.DefaultRequestHeaders.Remove(
                TestAuthenticationHandler.UserHeader);

            client.DefaultRequestHeaders.Add(
                TestAuthenticationHandler.UserHeader,
                other);

            // Request general recommendations.
            using var popularResponse = await client.GetAsync(
                "/api/recommendations/movies");

            var popularResponseBody =
                await popularResponse.Content.ReadAsStringAsync();

            Assert.True(
                popularResponse.IsSuccessStatusCode,
                $"General recommendation request failed.\n" +
                $"Status: {popularResponse.StatusCode}\n" +
                $"Body: {popularResponseBody}");

            var popular = Assert.Single(
                (await popularResponse.Content
                    .ReadFromJsonAsync<RecommendedMovie[]>())!);

            Assert.Equal(101, popular.TmdbMovieId);
            Assert.Null(popular.ContentScore);
        }
        finally
        {
            // Remove test data.
            await db.Users
                .Where(u => u.ClerkId == identity ||
                            u.ClerkId == other)
                .ExecuteDeleteAsync();

            await db.Media
                .Where(m => m.MediaId == reviewedId ||
                            m.MediaId == collectedId)
                .ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task MalformedDiscoveryResponseReturnsBadGateway()
    {
        var identity = $"recommend-{Guid.NewGuid():N}";

        await using var factory = new PaletteApplicationFactory(
            fixture.ConnectionString,
            () => new Transport(_ => "invalid-json"));

        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            TestAuthenticationHandler.UserHeader,
            identity);

        using var scope = factory.Services.CreateScope();

        try
        {
            using var response = await client.GetAsync(
                "/api/recommendations/movies");

            Assert.Equal(
                HttpStatusCode.BadGateway,
                response.StatusCode);

            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);
        }
        finally
        {
            await scope.ServiceProvider
                .GetRequiredService<PaletteDbContext>()
                .Users
                .Where(u => u.ClerkId == identity)
                .ExecuteDeleteAsync();
        }
    }

    private static Media MovieMedia(Guid id, int providerId) => new()
    {
        MediaId = id,
        MediaType = MediaType.Movie,
        Title = $"Movie {providerId}",
        Movie = new Movie
        {
            TmdbMovieId = providerId
        }
    };

    private sealed class Transport(
        Func<Uri, string> body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    body(request.RequestUri!),
                    Encoding.UTF8,
                    "application/json")
            });
    }
}