
using System.Security.Cryptography;
using System.Text;

namespace Backend.Features.Recommendations.Data;

public static class RecommendationCandidateId
{
    public static Guid Movie(int id) =>
        Create($"tmdb:movie:{id}");

    public static Guid Tv(int id) =>
        Create($"tmdb:tv:{id}");

    public static Guid Book(string id) =>
        Create($"googlebooks:book:{id}");

    public static Guid Game(int id) =>
        Create($"igdb:game:{id}");

    private static Guid Create(string identifier)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(identifier));

        return new Guid(bytes.AsSpan(0, 16));
    }
}