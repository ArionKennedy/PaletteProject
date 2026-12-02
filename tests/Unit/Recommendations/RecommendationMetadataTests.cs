using System.Net;
using System.Text;
using Backend.Features.Recommendations.Data;
using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;
using Palette.Api.Enums;
using Palette.Api.Models;

namespace Palette.Tests.Unit.Recommendations;

public sealed class RecommendationMetadataTests
{
    [Fact]
    public async Task SavedMoviesAndBooksUseProviderCreditsWithoutChangingOrdinaryDetails()
    {
        await using var db = CreateDatabase();
        var movie = MovieMedia(20);
        var book = new Media { MediaId = Guid.NewGuid(), Title = "Book", MediaType = MediaType.Book,
            Book = new Book { GoogleBooksId = "abc" } };
        db.AddRange(movie, book);
        await db.SaveChangesAsync();

        var requests = new List<string>();
        using var http = Client(uri =>
        {
            requests.Add(uri.PathAndQuery);
            return uri.PathAndQuery switch
            {
                "/movie/20?append_to_response=credits" => """
                    {"genres":[{"id":1,"name":"Drama"}],"runtime":110,"credits":{"crew":[
                    {"name":"Director","job":"Director"},{"name":"Writer","department":"Writing","job":"Screenplay"},
                    {"name":" writer ","job":"Novel"},{"name":"Not a director","job":"Assistant Director"}]},
                    "production_companies":[{"name":"Studio"}]}
                    """,
                "/volumes/abc?fields=volumeInfo(authors)" => """{"volumeInfo":{"authors":[" Novelist ","Novelist"]}}""",
                "/movie/20" => """{"id":20,"title":"Ordinary details"}""",
                _ => throw new InvalidOperationException(uri.ToString())
            };
        });
        var tmdb = new TmdbClient(http);
        var service = new MediaMetadataService(db, tmdb, new GoogleBooksClient(http));
        var features = await service.GetMediaFeaturesAsync([movie.MediaId, book.MediaId]);
        var saved = features.Single(f => f.MediaId == movie.MediaId);
        Assert.Equal("Drama", Assert.Single(saved.Genres));
        Assert.Equal("Writer", Assert.Single(saved.Authors));
        Assert.Equal("Director", Assert.Single(saved.Directors));
        Assert.Equal("Studio", Assert.Single(saved.Studios));
        Assert.Equal(110, saved.RuntimeMinutes);
        Assert.Equal("Novelist", Assert.Single(features.Single(f => f.MediaId == book.MediaId).Authors));

        // Selection/candidate mapping reuses the same details with a candidate's own identity.
        var details = await service.GetMovieDetailsAsync(20, default);
        var candidateId = Guid.NewGuid();
        var candidate = RecommendationContentMapper.Movie(candidateId, details!);
        Assert.Equal(candidateId, candidate.MediaId);
        Assert.Equal(saved.Directors.Single(), candidate.Directors.Single());
        Assert.Equal(saved.Authors.Single(), candidate.Authors.Single());
        Assert.Equal("Ordinary details", (await tmdb.LookupMovieAsync(20, default))!.Title);
        Assert.Equal(3, requests.Count);
    }

    [Fact]
    public async Task MissingFieldsAndOverBudgetItemsRetainStoredGenresAndRuntime()
    {
        await using var db = CreateDatabase();
        var movies = Enumerable.Range(1, 12).Select(MovieMedia).ToArray();
        db.AddRange(movies);
        await db.SaveChangesAsync();
        var calls = 0;
        using var http = Client(_ => { calls++; return """{"runtime":0}"""; });
        var service = new MediaMetadataService(db, new TmdbClient(http), new GoogleBooksClient(http));
        var features = await service.GetMediaFeaturesAsync(movies.Select(m => m.MediaId));
        Assert.Equal(10, calls);
        Assert.Equal(12, features.Count);
        Assert.All(features, f =>
        {
            Assert.Equal("Stored genre", Assert.Single(f.Genres));
            Assert.Equal(90, f.RuntimeMinutes);
            Assert.Empty(f.Authors);
        });
    }

    private static Media MovieMedia(int id) => new()
    {
        MediaId = Guid.NewGuid(), MediaType = MediaType.Movie, Title = $"Movie {id}",
        Movie = new Movie { TmdbMovieId = id, Genres = ["Stored genre"], RuntimeMinutes = 90 }
    };

    private static PaletteDbContext CreateDatabase() => new(new DbContextOptionsBuilder<PaletteDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static HttpClient Client(Func<Uri, string> body) =>
        new(new Transport(body)) { BaseAddress = new Uri("https://provider.test/") };

    private sealed class Transport(Func<Uri, string> body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body(request.RequestUri!), Encoding.UTF8, "application/json")
            });
    }
}
