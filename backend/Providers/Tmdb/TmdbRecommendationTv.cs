
namespace Backend.Providers.Tmdb;

public sealed class TmdbRecommendationTv
{
    public int Id { get; init; }

    public string? Name { get; init; }

    public string? PosterPath { get; init; }

    public string? FirstAirDate { get; init; }

    public int? NumberOfSeasons { get; init; }

    public float? VoteAverage { get; init; }

    public int VoteCount { get; init; }

    public TmdbRecommendationTvGenre[]? Genres { get; init; }

    public TmdbRecommendationTvCreator[]? CreatedBy { get; init; }

    public TmdbRecommendationTvCompany[]? ProductionCompanies { get; init; }
}

public sealed class TmdbRecommendationTvGenre
{
    public int Id { get; init; }

    public string? Name { get; init; }
}

public sealed class TmdbRecommendationTvCreator
{
    public int Id { get; init; }

    public string? Name { get; init; }
}

public sealed class TmdbRecommendationTvCompany
{
    public int Id { get; init; }

    public string? Name { get; init; }
}