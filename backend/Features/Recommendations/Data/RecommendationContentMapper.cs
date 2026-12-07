
using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
using Backend.Providers.Igdb;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations.Data;

public static class RecommendationContentMapper
{
    public static MediaFeatures Movie(
        Guid id,
        TmdbRecommendationMovie details,
        MediaFeatures? stored = null)
    {
        var genres = Names(details.Genres?.Select(g => g.Name));
        var crew = details.Credits?.Crew ?? [];

        return new MediaFeatures(
            id,
            "movie",
            Genres: genres.Length > 0
                ? genres
                : stored?.Genres ?? [],
            Authors: Names(crew.Where(c =>
                c.Department == "Writing" ||
                c.Job is "Writer" or "Screenplay" or "Story"
                    or "Novel" or "Book" or "Author")
                .Select(c => c.Name)),
            Directors: Names(crew.Where(c =>
                c.Job == "Director")
                .Select(c => c.Name)),
            Studios: Names(details.ProductionCompanies?
                .Select(c => c.Name)),
            Publishers: [],
            RuntimeMinutes: details.Runtime is > 0
                ? details.Runtime
                : stored?.RuntimeMinutes);
    }

    public static MediaFeatures Tv(
        Guid id,
        TmdbRecommendationTv details,
        MediaFeatures? stored = null)
    {
        var genres = Names(details.Genres?
            .Select(g => g.Name));

        var creators = Names(details.CreatedBy?
            .Select(c => c.Name));

        var studios = Names(details.ProductionCompanies?
            .Select(c => c.Name));

        return new MediaFeatures(
            id,
            "tv",
            Genres: genres.Length > 0
                ? genres
                : stored?.Genres ?? [],
            Authors: creators.Length > 0
                ? creators
                : stored?.Authors ?? [],
            Directors: stored?.Directors ?? [],
            Studios: studios.Length > 0
                ? studios
                : stored?.Studios ?? [],
            Publishers: [],
            NumberOfSeasons: details.NumberOfSeasons is > 0
                ? details.NumberOfSeasons
                : stored?.NumberOfSeasons);
    }

    // Maps Google Books metadata into recommendation features.
    public static MediaFeatures Book(
        Guid id,
        GoogleBooksVolume details,
        MediaFeatures? stored = null)
    {
        var info = details.VolumeInfo;

        var genres = BookGenres(info.Categories);
        var authors = Names(info.Authors);
        var publishers = Names([info.Publisher]);

        return new MediaFeatures(
            id,
            "book",
            Genres: genres.Length > 0
                ? genres
                : stored?.Genres ?? [],
            Authors: authors.Length > 0
                ? authors
                : stored?.Authors ?? [],
            Directors: [],
            Studios: [],
            Publishers: publishers.Length > 0
                ? publishers
                : stored?.Publishers ?? [],
            PageCount: info.PageCount is > 0
                ? info.PageCount
                : stored?.PageCount);
    }

    public static MediaFeatures Game(
        Guid id,
        IgdbGame details,
        MediaFeatures? stored = null)
    {
        var genres = Names(details.Genres?.Select(genre => genre.Name));

        return new MediaFeatures(
            id,
            "game",
            Genres: genres.Length > 0
                ? genres
                : stored?.Genres ?? [],
            Authors: stored?.Authors ?? [],
            Directors: stored?.Directors ?? [],
            Studios: stored?.Studios ?? [],
            Publishers: stored?.Publishers ?? []);
    }

    // Normalizes hierarchical Google Books categories.
    private static string[] BookGenres(
        IEnumerable<string>? categories)
    {
        return Names(
            categories?.SelectMany(category =>
                category.Split(
                    '/',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)));
    }

    // Removes empty and duplicate metadata values.
    internal static string[] Names(
        IEnumerable<string?>? names) =>
        names?
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
}
