using System.Net;
using System.Text;
using Backend.Features.Recommendations.Discovery;
using Backend.Providers.Igdb;
using Microsoft.Extensions.Options;

namespace Palette.Tests.Unit.Recommendations;

public sealed class IgdbCandidateDiscoveryTests
{
    [Fact]
    public async Task DiscoveryResolvesPreferredGenreNamesAndMapsCandidateFeatures()
    {
        var requests = new List<(string Path, string Body)>();

        using var http = new HttpClient(new Transport(async (request, token) =>
        {
            var body = await request.Content!.ReadAsStringAsync(token);
            requests.Add((request.RequestUri!.AbsolutePath, body));

            var response = request.RequestUri.AbsolutePath switch
            {
                "/v4/genres" => """
                    [
                      { "id": 12, "name": "Role-playing (RPG)" },
                      { "id": 31, "name": "Adventure" }
                    ]
                    """,
                "/v4/games" => """
                    [{
                      "id": 1942,
                      "name": "The Witcher 3",
                      "first_release_date": 1431993600,
                      "cover": { "image_id": "co1wyy" },
                      "genres": [{ "id": 12, "name": "Role-playing (RPG)" }],
                      "rating": 95.0,
                      "rating_count": 120
                    }]
                    """,
                _ => throw new InvalidOperationException(request.RequestUri.ToString())
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    response, Encoding.UTF8, "application/json")
            };
        }))
        {
            BaseAddress = new Uri("https://igdb.example/v4/")
        };

        var service = new IgdbCandidateDiscoveryService(
            new IgdbClient(http),
            Options.Create(new IgdbOptions
            {
                ImageBaseUrl = "https://images.example/"
            }));

        var game = Assert.Single(await service.DiscoverVideoGamesAsync(
            ["role-playing (rpg)"], 30, CancellationToken.None));

        Assert.Equal(2, requests.Count);
        Assert.Equal("fields id,name; limit 100;", requests[0].Body);
        Assert.Contains("where genres = (12);", requests[1].Body);
        Assert.Equal("The Witcher 3", game.Name);
        Assert.Equal(
            "https://images.example/t_cover_big/co1wyy.jpg",
            game.CoverImageUrl);
        Assert.Equal("2015-05-19", game.ReleaseDate);
        Assert.Equal("Role-playing (RPG)", Assert.Single(game.Genres));
        Assert.Equal(120, game.RatingCount);
        Assert.Equal(4.75f, game.Rating);
    }

    private sealed class Transport(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
