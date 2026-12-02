namespace Backend.Providers.Tmdb;

public sealed record TmdbRecommendationMovie(
    List<TmdbGenre>? Genres,
    int? Runtime,
    TmdbCredits? Credits,
    List<TmdbProductionCompany>? ProductionCompanies,
    int VoteCount = 0,
    float? VoteAverage = null);

public sealed record TmdbProductionCompany(string? Name);
public sealed record TmdbCredits(List<TmdbCrewMember>? Crew);
public sealed record TmdbCrewMember(string? Name, string? Job, string? Department);
