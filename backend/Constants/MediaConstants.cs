namespace Backend.Constants;


public static class MediaConstants
{
    public const string MEDIA_TYPE_MOVIE = "movie";
    public const string MEDIA_TYPE_TV = "tv";
    public const string MEDIA_TYPE_BOOK = "book";
    public const string MEDIA_TYPE_GAME = "game";

    public static readonly IReadOnlyList<string> SUPPORTED_MEDIA_TYPES = Array.AsReadOnly(
    [
        MEDIA_TYPE_MOVIE,
        MEDIA_TYPE_TV,
        MEDIA_TYPE_BOOK,
        MEDIA_TYPE_GAME
    ]);
}
