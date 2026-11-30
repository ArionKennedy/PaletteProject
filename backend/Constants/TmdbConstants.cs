
namespace Backend.Constants;

public static class TmdbConstants
{
    public const string PROVIDER_NAME = "tmdb";
    public const string CONFIG_SECTION = "Tmdb";

    // Relative to BaseUrl, so they must NOT start with a slash.
    public const string SEARCH_MOVIE_PATH = "search/movie";
    public const string MOVIE_PATH = "movie";

    // Movie recommendation discovery.
    public const string DISCOVER_MOVIE_PATH = "discover/movie";
    public const string MOVIE_GENRES_PATH = "genre/movie/list";

    public const string SEARCH_TV_PATH = "search/tv";
    public const string TV_PATH = "tv";

    // TV recommendation discovery.
    public const string DISCOVER_TV_PATH = "discover/tv";
    public const string TV_GENRES_PATH = "genre/tv/list";

    public const string BEARER_SCHEME = "Bearer";
    public const string RELEASE_DATE_FORMAT = "yyyy-MM-dd";
    public const int DEFAULT_TIMEOUT_SECONDS = 10;
}