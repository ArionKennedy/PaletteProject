using System.Net;
using System.Text.Json;
using Backend.Constants;

namespace Backend.Providers.GoogleBooks;

public sealed class GoogleBooksClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web)
        {
            RespectNullableAnnotations = true
        };

    public async Task<GoogleBooksSearchResponse> SearchAsync(
        string query,
        int maxResults,
        CancellationToken cancellationToken)
    {
        var path =
            $"{GoogleBooksConstants.SEARCH_PATH}" +
            $"?q={Uri.EscapeDataString(query)}" +
            $"&maxResults={maxResults}";

        using var response = await httpClient.GetAsync(
            path,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadBodyAsync<GoogleBooksSearchResponse>(
            response,
            cancellationToken);
    }

    public async Task<GoogleBooksVolume?> LookupAsync(
        string volumeId,
        CancellationToken cancellationToken)
    {
        var path =
            $"{GoogleBooksConstants.VOLUME_PATH}/" +
            Uri.EscapeDataString(volumeId);

        using var response = await httpClient.GetAsync(
            path,
            cancellationToken);

        // Preserve existing handling of unknown volume IDs.
        if (response.StatusCode ==
            HttpStatusCode.ServiceUnavailable)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await ReadBodyAsync<GoogleBooksVolume>(
            response,
            cancellationToken);
    }

    // Retrieves author metadata for mixed-media recommendations.
    public async Task<IReadOnlyList<string>>
        LookupRecommendationAuthorsAsync(
            string volumeId,
            CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(
            $"{GoogleBooksConstants.VOLUME_PATH}/" +
            $"{Uri.EscapeDataString(volumeId)}" +
            "?fields=volumeInfo(authors)",
            cancellationToken);

        if (response.StatusCode is
            HttpStatusCode.NotFound or
            HttpStatusCode.ServiceUnavailable)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();

        var volume = await ReadBodyAsync<RecommendationVolume>(
            response,
            cancellationToken);

        return volume.VolumeInfo?.Authors ?? [];
    }

    // Retrieves full metadata for book recommendations.
    public async Task<GoogleBooksVolume?>
        LookupRecommendationBookAsync(
            string volumeId,
            CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(volumeId))
        {
            throw new ArgumentException(
                "A volume ID is required.",
                nameof(volumeId));
        }

        var path =
            $"{GoogleBooksConstants.VOLUME_PATH}/" +
            Uri.EscapeDataString(volumeId.Trim());

        using var response = await httpClient.GetAsync(
            path,
            cancellationToken);

        if (response.StatusCode is
            HttpStatusCode.NotFound or
            HttpStatusCode.ServiceUnavailable)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await ReadBodyAsync<GoogleBooksVolume>(
            response,
            cancellationToken);
    }

    // Discovers candidate books using preference-based queries.
    public async Task<GoogleBooksSearchResponse>
        DiscoverBooksAsync(
            string query,
            int maxResults = 40,
            int startIndex = 0,
            CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException(
                "A discovery query is required.",
                nameof(query));
        }

        if (maxResults < 1 || maxResults > 40)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxResults));
        }

        if (startIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(startIndex));
        }

        var path =
            $"{GoogleBooksConstants.SEARCH_PATH}" +
            $"?q={Uri.EscapeDataString(query.Trim())}" +
            $"&maxResults={maxResults}" +
            $"&startIndex={startIndex}" +
            "&printType=books" +
            "&orderBy=relevance";

        using var response = await httpClient.GetAsync(
            path,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadBodyAsync<GoogleBooksSearchResponse>(
            response,
            cancellationToken);
    }

    private sealed record RecommendationVolume(
        RecommendationVolumeInfo? VolumeInfo);

    private sealed record RecommendationVolumeInfo(
        List<string>? Authors);

    private static async Task<T> ReadBodyAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
        where T : class
    {
        var body = await response.Content.ReadFromJsonAsync<T>(
            JsonOptions,
            cancellationToken);

        return body ?? throw new JsonException(
            "GoogleBooks returned an empty response body.");
    }
}