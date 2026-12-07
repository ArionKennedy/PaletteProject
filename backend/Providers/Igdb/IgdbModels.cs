using System.Text.Json.Serialization;
namespace Backend.Providers.Igdb;

public sealed record IgdbGame(
    int Id,
    string Name,
    string? Summary,
    [property: JsonPropertyName("first_release_date")] long? FirstReleaseDate,
    IgdbCover? Cover,
    [property: JsonPropertyName("genres")] IReadOnlyList<IgdbGenre>? Genres = null,
    double? Rating = null,
    [property: JsonPropertyName("rating_count")] int? RatingCount = null);

public sealed record IgdbCover(
    [property: JsonPropertyName("image_id")] string ImageId);

public sealed record IgdbGenre(int Id, string Name);