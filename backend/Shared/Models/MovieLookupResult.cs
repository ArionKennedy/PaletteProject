using Backend.Constants;

namespace Backend.Shared.Models;

public sealed record MovieLookupResult(
    string ExternalId,
    string Title,
    DateOnly? ReleaseDate,
    string? Description,
    string? PosterUrl,
    int? Runtime,
    string[]? Genres = null)
    : MediaLookupResult(
        ExternalId,
        Title,
        ReleaseDate,
        Description,
        PosterUrl,
        MediaConstants.MEDIA_TYPE_MOVIE);