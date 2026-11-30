using Backend.Providers.Tmdb;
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

    internal static string[] Names(
        IEnumerable<string?>? names) =>
        names?
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
}