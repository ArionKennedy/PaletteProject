using Backend.Providers.GoogleBooks;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations.Discovery;

public sealed class BookCandidateDiscoveryService
{
    private readonly GoogleBooksClient _booksClient;

    private const int MaxPreferredGenres = 3;
    private const int MaxPreferredAuthors = 2;
    private const int MaxPreferredPublishers = 1;

    private const int ResultsPerQuery = 40;

    // General discovery categories for users without preferences.
    private static readonly string[] GeneralCategories =
    [
        "Fiction",
        "Fantasy",
        "Science Fiction",
        "Mystery",
        "Biography"
    ];

    public BookCandidateDiscoveryService(
        GoogleBooksClient booksClient)
    {
        ArgumentNullException.ThrowIfNull(booksClient);

        _booksClient = booksClient;
    }

    // Discovers books using the user's learned preferences.
    public async Task<IReadOnlyList<GoogleBooksVolume>> DiscoverAsync(
        UserPreferenceProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var queries = BuildPreferenceQueries(profile);

        if (queries.Count == 0)
        {
            return await DiscoverGeneralAsync(
                cancellationToken);
        }

        return await DiscoverQueriesAsync(
            queries,
            cancellationToken);
    }

    // Discovers general candidates for cold-start recommendations.
    public async Task<IReadOnlyList<GoogleBooksVolume>>
        DiscoverGeneralAsync(
            CancellationToken cancellationToken = default)
    {
        var queries = GeneralCategories
            .Select(category =>
                BuildQuery("subject", category));

        return await DiscoverQueriesAsync(
            queries,
            cancellationToken);
    }

    // Constructs search queries from positive preferences.
    private static IReadOnlyList<string> BuildPreferenceQueries(
        UserPreferenceProfile profile)
    {
        var queries = new List<string>();

        queries.AddRange(
            GetPreferredValues(
                profile.GenrePreferences,
                MaxPreferredGenres)
            .Select(genre =>
                BuildQuery("subject", genre)));

        queries.AddRange(
            GetPreferredValues(
                profile.AuthorPreferences,
                MaxPreferredAuthors)
            .Select(author =>
                BuildQuery("inauthor", author)));

        queries.AddRange(
            GetPreferredValues(
                profile.PublisherPreferences,
                MaxPreferredPublishers)
            .Select(publisher =>
                BuildQuery("inpublisher", publisher)));

        return queries
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    // Retrieves the highest-weighted positive preferences.
    private static IEnumerable<string> GetPreferredValues(
        IReadOnlyDictionary<string, float> preferences,
        int limit)
    {
        return preferences
            .Where(preference =>
                !string.IsNullOrWhiteSpace(preference.Key) &&
                float.IsFinite(preference.Value) &&
                preference.Value > 0f)
            .OrderByDescending(preference =>
                preference.Value)
            .ThenBy(
                preference => preference.Key,
                StringComparer.OrdinalIgnoreCase)
            .Select(preference =>
                preference.Key.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(limit);
    }

    // Builds a Google Books search query.
    private static string BuildQuery(
        string field,
        string value)
    {
        var sanitizedValue = value
            .Replace("\"", " ")
            .Trim();

        return $"{field}:\"{sanitizedValue}\"";
    }

    // Executes discovery queries and removes duplicate volumes.
    private async Task<IReadOnlyList<GoogleBooksVolume>>
        DiscoverQueriesAsync(
            IEnumerable<string> queries,
            CancellationToken cancellationToken)
    {
        var candidates =
            new Dictionary<string, GoogleBooksVolume>(
                StringComparer.Ordinal);

        foreach (var query in queries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var response = await _booksClient.DiscoverBooksAsync(
                query,
                maxResults: ResultsPerQuery,
                cancellationToken: cancellationToken);

            if (response.Items is null)
                continue;

            foreach (var book in response.Items)
            {
                if (string.IsNullOrWhiteSpace(book.Id))
                    continue;

                if (string.IsNullOrWhiteSpace(
                    book.VolumeInfo.Title))
                {
                    continue;
                }

                candidates.TryAdd(book.Id, book);
            }
        }

        return candidates.Values.ToArray();
    }
}