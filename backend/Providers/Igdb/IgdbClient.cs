using System.Text;
using System.Text.Json;
using Backend.Constants;

namespace Backend.Providers.Igdb;

public sealed class IgdbClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true
    };

    private const string SearchFields = "name,first_release_date,cover.image_id";
    private const string LookupFields =
        "name,first_release_date,summary,cover.image_id,genres.name";
    private const string RecommendationFields =
        "name,summary,first_release_date,cover.image_id,genres.name,rating,rating_count";
    private const string GenreFields = "id,name";

    public async Task<List<IgdbGame>> SearchAsync(
        string query,
        int maxResults,
        CancellationToken cancellationToken)
    {
        var body = $"search \"{EscapeQuery(query)}\"; fields {SearchFields}; limit {maxResults};";
        return await PostAsync(body, cancellationToken);
    }

    public async Task<IgdbGame?> LookupAsync(
        int gameId,
        CancellationToken cancellationToken)
    {
        var body = $"fields {LookupFields}; where id = {gameId};";
        var games = await PostAsync(body, cancellationToken);

        // IGDB answers 200 with [] for an unknown id, so "not found" is an empty list.
        return games.FirstOrDefault();
    }

    public Task<List<IgdbGenre>> GetGenresAsync(
        CancellationToken cancellationToken)
    {
        return PostAsync<IgdbGenre>(
            IgdbConstants.GENRES_PATH,
            $"fields {GenreFields}; limit 100;",
            cancellationToken);
    }

    public async Task<List<IgdbGame>> DiscoverAsync(
        IReadOnlyList<int> genreIds,
        int maxResults,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(genreIds);

        var ids = genreIds
            .Where(id => id > 0)
            .Distinct()
            .ToArray();

        var genreFilter = ids.Length == 0
            ? string.Empty
            : $" where genres = ({string.Join(",", ids)});";

        var body =
            $"fields {RecommendationFields};{genreFilter} sort rating desc; limit {maxResults};";

        return await PostAsync(body, cancellationToken);
    }

    public async Task<List<IgdbGame>> DiscoverGeneralAsync(
        int maxResults,
        CancellationToken cancellationToken)
    {
        var body =
            $"fields {RecommendationFields}; where rating != null & rating_count > 10; sort rating desc; limit {maxResults};";

        return await PostAsync(body, cancellationToken);
    }

    private async Task<List<IgdbGame>> PostAsync(string body, CancellationToken cancellationToken)
    {
        return await PostAsync<IgdbGame>(
            IgdbConstants.SEARCH_PATH, body, cancellationToken);
    }

    private async Task<List<T>> PostAsync<T>(
        string endpoint,
        string body,
        CancellationToken cancellationToken)
    {
        // IGDB reads the query (Apicalypse) from a plain-text body, not JSON.
        using var content = new StringContent(body, Encoding.UTF8, "text/plain");
        using var response = await httpClient.PostAsync(endpoint, content, cancellationToken);
        response.EnsureSuccessStatusCode();

        var results = await response.Content.ReadFromJsonAsync<List<T>>(JsonOptions, cancellationToken);

        return results ?? throw new JsonException("IGDB returned an empty response body.");
    }

    // The query sits inside "..." in the request body, so a quote or backslash
    // from the user would break out of the string and produce a bad query.
    private static string EscapeQuery(string query) =>
        query.Replace("\\", "\\\\").Replace("\"", "\\\"");

}
