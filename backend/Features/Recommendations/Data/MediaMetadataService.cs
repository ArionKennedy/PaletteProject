using System.Net;
using Backend.Constants;
using Backend.Providers;
using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
using Backend.Providers.Igdb;
using Backend.Shared.Errors;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;
using Palette.Api.Models;
using Palette.Api.MachineLearning.ContentBased;

namespace Backend.Features.Recommendations.Data;

public sealed class MediaMetadataService
{
    private readonly PaletteDbContext _dbContext;
    private readonly TmdbClient _tmdb;
    private readonly GoogleBooksClient _books;
    private readonly IgdbClient? _igdb;

    private readonly Dictionary<int, TmdbRecommendationMovie?>
        _movieDetails = new();

    private readonly Dictionary<int, TmdbRecommendationTv?>
        _tvDetails = new();

    private readonly Dictionary<string, GoogleBooksVolume?>
        _bookDetails = new(StringComparer.Ordinal);

    private readonly Dictionary<int, IgdbGame?>
        _gameDetails = new();

    private bool _tmdbRateLimited;

    private const int MaxSavedLookups = 10;

    public MediaMetadataService(
        PaletteDbContext dbContext,
        TmdbClient tmdb,
        GoogleBooksClient books,
        IgdbClient? igdb = null)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
        _tmdb = tmdb;
        _books = books;
        _igdb = igdb;
    }

    public Task<TmdbRecommendationMovie?> GetMovieDetailsAsync(
        int movieId,
        CancellationToken token)
    {
        return GetCachedDetailsAsync(
            _movieDetails,
            movieId,
            TmdbConstants.PROVIDER_NAME,
            () => _tmdb.LookupRecommendationMovieAsync(movieId, token),
            token);
    }

    public Task<TmdbRecommendationTv?> GetTvDetailsAsync(
        int tvId,
        CancellationToken token)
    {
        return GetCachedDetailsAsync(
            _tvDetails,
            tvId,
            TmdbConstants.PROVIDER_NAME,
            () => _tmdb.LookupRecommendationTvAsync(tvId, token),
            token);
    }

    public Task<TmdbRecommendationMovie?> TryGetMovieDetailsAsync(
        int movieId,
        CancellationToken token)
    {
        return TryGetTmdbDetailsAsync(
            _movieDetails,
            movieId,
            () => GetMovieDetailsAsync(movieId, token),
            token);
    }

    public Task<TmdbRecommendationTv?> TryGetTvDetailsAsync(
        int tvId,
        CancellationToken token)
    {
        return TryGetTmdbDetailsAsync(
            _tvDetails,
            tvId,
            () => GetTvDetailsAsync(tvId, token),
            token);
    }

    public Task<IgdbGame?> GetGameDetailsAsync(
        int gameId,
        CancellationToken token)
    {
        if (_igdb is null)
            return Task.FromResult<IgdbGame?>(null);

        return GetCachedDetailsAsync(
            _gameDetails,
            gameId,
            IgdbConstants.PROVIDER_NAME,
            () => _igdb.LookupAsync(gameId, token),
            token);
    }

    public async Task<IgdbGame?> TryGetGameDetailsAsync(
        int gameId,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (_gameDetails.TryGetValue(gameId, out var cachedDetails))
            return cachedDetails;

        if (_igdb is null)
            return null;

        try
        {
            return await GetGameDetailsAsync(gameId, token);
        }
        catch (ProviderUnavailableException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<GoogleBooksVolume?> GetBookDetailsAsync(
        string bookId,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(bookId))
        {
            throw new ArgumentException(
                "A book ID is required.",
                nameof(bookId));
        }

        bookId = bookId.Trim();

        return await GetCachedDetailsAsync(
            _bookDetails,
            bookId,
            GoogleBooksConstants.PROVIDER_NAME,
            () => _books.LookupRecommendationBookAsync(bookId, token),
            token);
    }

    private async Task<TDetails?> TryGetTmdbDetailsAsync<TDetails>(
        Dictionary<int, TDetails?> cache,
        int id,
        Func<Task<TDetails?>> lookup,
        CancellationToken token)
        where TDetails : class
    {
        token.ThrowIfCancellationRequested();

        // Cached metadata remains available after rate limiting.
        if (cache.TryGetValue(id, out var cachedDetails))
            return cachedDetails;

        // Avoid further optional requests after TMDB returns 429.
        if (_tmdbRateLimited)
            return null;

        try
        {
            return await lookup();
        }
        catch (ProviderUnavailableException exception)
        {
            token.ThrowIfCancellationRequested();

            if (exception.InnerException is HttpRequestException
                {
                    StatusCode: HttpStatusCode.TooManyRequests
                })
            {
                _tmdbRateLimited = true;
            }

            return null;
        }
    }

    private static async Task<TDetails?>
        GetCachedDetailsAsync<TId, TDetails>(
            Dictionary<TId, TDetails?> cache,
            TId id,
            string provider,
            Func<Task<TDetails?>> lookup,
            CancellationToken token)
        where TId : notnull
        where TDetails : class
    {
        token.ThrowIfCancellationRequested();

        if (!cache.TryGetValue(id, out var details))
        {
            details = await ProviderCallGuard.RunAsync(
                provider, lookup, token);

            cache.Add(id, details);
        }

        return details;
    }

    public async Task<MediaFeatures?> GetMediaFeaturesAsync(
        Guid mediaId,
        CancellationToken cancellationToken = default)
    {
        var media = await CreateMediaQuery()
            .FirstOrDefaultAsync(
                item => item.MediaId == mediaId,
                cancellationToken);

        return media is null
            ? null
            : MapStoredFeatures(media);
    }

    public async Task<IReadOnlyList<MediaFeatures>> GetMediaFeaturesAsync(
        IEnumerable<Guid> mediaIds,
        CancellationToken cancellationToken = default,
        string? mediaType = null)
    {
        ArgumentNullException.ThrowIfNull(mediaIds);

        var normalizedMediaType =
            mediaType?.Trim().ToLowerInvariant();

        if (normalizedMediaType is not null &&
            normalizedMediaType is not
                ("movie" or "tv" or "book" or "game"))
        {
            throw new ArgumentException(
                "Unsupported media type.",
                nameof(mediaType));
        }

        var ids = mediaIds.Distinct().ToArray();

        if (ids.Length == 0)
            return [];

        var catalog = await CreateMediaQuery()
            .Where(item => ids.Contains(item.MediaId))
            .ToDictionaryAsync(
                item => item.MediaId,
                cancellationToken);

        var features = new List<MediaFeatures>(catalog.Count);
        var remaining = MaxSavedLookups;
        var unavailable = new HashSet<string>();

        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!catalog.TryGetValue(id, out var item))
                continue;

            var feature = MapStoredFeatures(item);

            if (normalizedMediaType is not null &&
                feature.MediaType != normalizedMediaType)
            {
                continue;
            }

            if (remaining > 0 &&
                !unavailable.Contains(feature.MediaType) &&
                CanEnrich(item))
            {
                remaining--;

                try
                {
                    feature = await EnrichFeaturesAsync(
                        item,
                        feature,
                        normalizedMediaType,
                        cancellationToken);
                }
                catch (ProviderUnavailableException)
                {
                    unavailable.Add(feature.MediaType);
                }
            }

            features.Add(feature);
        }

        return features;
    }

    private static bool CanEnrich(Media media)
    {
        return media.Movie is { TmdbMovieId: > 0 } ||
            media.TvShow is { TmdbTvId: > 0 } ||
            !string.IsNullOrWhiteSpace(media.Book?.GoogleBooksId) ||
            media.Game is { IgdbGameId: > 0 };
    }

    private async Task<MediaFeatures> EnrichFeaturesAsync(
        Media media,
        MediaFeatures feature,
        string? mediaType,
        CancellationToken token)
    {
        var id = media.MediaId;

        if (media.Movie is { TmdbMovieId: > 0 } movie)
        {
            var details = await GetMovieDetailsAsync(
                movie.TmdbMovieId, token);

            return details is null
                ? feature
                : RecommendationContentMapper.Movie(
                    id, details, feature);
        }

        if (media.TvShow is { TmdbTvId: > 0 } tv)
        {
            var details = await GetTvDetailsAsync(
                tv.TmdbTvId, token);

            return details is null
                ? feature
                : RecommendationContentMapper.Tv(
                    id, details, feature);
        }

        if (media.Book is { } book &&
            !string.IsNullOrWhiteSpace(book.GoogleBooksId))
        {
            if (mediaType == "book")
            {
                var details = await GetBookDetailsAsync(
                    book.GoogleBooksId, token);

                return details is null
                    ? feature
                    : RecommendationContentMapper.Book(
                        id, details, feature);
            }

            var authors = await ProviderCallGuard.RunAsync(
                GoogleBooksConstants.PROVIDER_NAME,
                () => _books.LookupRecommendationAuthorsAsync(
                    book.GoogleBooksId, token),
                token);

            return feature with
            {
                Authors = RecommendationContentMapper.Names(authors)
            };
        }

        if (media.Game is { IgdbGameId: > 0 } game)
        {
            var details = await TryGetGameDetailsAsync(
                game.IgdbGameId, token);

            return details is null
                ? feature
                : RecommendationContentMapper.Game(
                    id, details, feature);
        }

        return feature;
    }

    public async Task<IReadOnlyList<MediaFeatures>>
        GetAllMediaFeaturesAsync(
            CancellationToken cancellationToken = default)
    {
        var media = await CreateMediaQuery()
            .ToListAsync(cancellationToken);

        return media.Select(MapStoredFeatures).ToArray();
    }

    private static MediaFeatures MapStoredFeatures(Media media)
    {
        return MediaFeatureMapper.Map(
            media,
            genres: media.Movie?.Genres);
    }

    private IQueryable<Media> CreateMediaQuery()
    {
        return _dbContext.Media
            .AsNoTracking()
            .Include(media => media.Movie)
            .Include(media => media.TvShow)
            .Include(media => media.Book)
            .Include(media => media.Game);
    }
}
