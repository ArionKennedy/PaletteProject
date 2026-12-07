using Backend.Constants;
using Backend.Providers.Igdb;
using Microsoft.Extensions.Options;

namespace Backend.Features.Recommendations.Discovery;

public sealed record IgdbVideoGameSummary(
    int Id,
    string Name,
    string? CoverImageUrl,
    string? ReleaseDate,
    IReadOnlyList<string> Genres,
    int RatingCount,
    float? Rating);

public sealed class IgdbCandidateDiscoveryService(
    IgdbClient client,
    IOptions<IgdbOptions> options)
{
    public async Task<IReadOnlyList<IgdbVideoGameSummary>>
        DiscoverVideoGamesAsync(
            IReadOnlyList<string> genres,
            int maxResults = 20,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(genres);

        var preferredGenres = genres
            .Where(genre => !string.IsNullOrWhiteSpace(genre))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (preferredGenres.Count == 0)
            return [];

        var igdbGenres = await client.GetGenresAsync(cancellationToken);
        var genreIds = igdbGenres
            .Where(genre => preferredGenres.Contains(genre.Name))
            .Select(genre => genre.Id)
            .Distinct()
            .ToArray();

        if (genreIds.Length == 0)
            return [];

        var games = await client.DiscoverAsync(
            genreIds, Math.Clamp(maxResults, 1, 500), cancellationToken);

        return games
            .Select(Map)
            .ToArray();
    }

    public async Task<IReadOnlyList<IgdbVideoGameSummary>>
        DiscoverGeneralVideoGamesAsync(
            CancellationToken cancellationToken = default)
    {
        var games = await client.DiscoverGeneralAsync(
            50, cancellationToken);

        return games
            .Select(Map)
            .ToArray();
    }

    private IgdbVideoGameSummary Map(IgdbGame game)
    {
        var genreNames = game.Genres?
            .Select(genre => genre.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];

        string? releaseDate = IgdbMapper.ParseReleaseDate(
            game.FirstReleaseDate)?.ToString("yyyy-MM-dd");

        float? rating = game.Rating is > 0 and <= 100
            ? (float)(game.Rating.Value / 20d)
            : null;

        return new IgdbVideoGameSummary(
            game.Id,
            game.Name,
            IgdbMapper.BuildPosterUrl(
                options.Value.ImageBaseUrl,
                game.Cover?.ImageId),
            releaseDate,
            genreNames,
            game.RatingCount ?? 0,
            rating);
    }
}
