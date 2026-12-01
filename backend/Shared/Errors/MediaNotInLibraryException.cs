namespace Backend.Shared.Errors;

/// <summary>The media exists in the catalog but is not in the caller's library (HTTP 404).</summary>
public sealed class MediaNotInLibraryException(string mediaType)
    : ApiException(
        StatusCodes.Status404NotFound,
        "Media not in library",
        $"This {mediaType} must be in your library before rating or reviewing it.")
{
}
