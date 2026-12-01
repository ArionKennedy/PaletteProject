using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Backend.Constants;
using Backend.Providers;
using Backend.Providers.GoogleBooks;
using Backend.Providers.Tmdb;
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

    private readonly Dictionary<int, TmdbRecommendationMovie?>
        _movieDetails = new();

    private readonly Dictionary<int, TmdbRecommendationTv?>
        _tvDetails = new();

    private readonly Dictionary<string, GoogleBooksVolume?>
        _bookDetails = new(StringComparer.Ordinal);

    private const int MaxSavedLookups = 10;

    // Initializes the media metadata service.
    public MediaMetadataService(
        PaletteDbContext dbContext,
        TmdbClient tmdb,
        GoogleBooksClient books)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
        _tmdb = tmdb;
        _books = books;
    }

    // Retrieves and caches movie recommendation metadata.
    public async Task<TmdbRecommendationMovie?> GetMovieDetailsAsync(
        int movieId,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (!_movieDetails.TryGetValue(movieId, out var details))
        {
            details = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _tmdb.LookupRecommendationMovieAsync(
                    movieId,
                    token),
                token);

            _movieDetails.Add(movieId, details);
        }

        return details;
    }

    // Retrieves and caches TV recommendation metadata.
    public async Task<TmdbRecommendationTv?> GetTvDetailsAsync(
        int tvId,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (!_tvDetails.TryGetValue(tvId, out var details))
        {
            details = await ProviderCallGuard.RunAsync(
                TmdbConstants.PROVIDER_NAME,
                () => _tmdb.LookupRecommendationTvAsync(
                    tvId,
                    token),
                token);

            _tvDetails.Add(tvId, details);
        }

        return details;
    }

    // Retrieves and caches book recommendation metadata.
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

        if (!_bookDetails.TryGetValue(bookId, out var details))
        {
            details = await ProviderCallGuard.RunAsync(
                GoogleBooksConstants.PROVIDER_NAME,
                () => _books.LookupRecommendationBookAsync(
                    bookId,
                    token),
                token);

            _bookDetails.Add(bookId, details);
        }

        return details;
    }

    // Retrieves recommendation features for a single media item.
    public async Task<MediaFeatures?> GetMediaFeaturesAsync(
        Guid mediaId,
        CancellationToken cancellationToken = default)
    {
        var media = await CreateMediaQuery()
            .FirstOrDefaultAsync(
                item => item.MediaId == mediaId,
                cancellationToken);

        return media == null
            ? null
            : MapStoredFeatures(media);
    }

    // Retrieves recommendation features for multiple media items.
    // An optional media type restricts metadata enrichment to
    // relevant media without consuming unrelated lookup budgets.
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

        var ids = mediaIds
            .Distinct()
            .ToArray();

        if (ids.Length == 0)
        {
            return [];
        }

        var media = await CreateMediaQuery()
            .Where(item => ids.Contains(item.MediaId))
            .ToListAsync(cancellationToken);

        var catalog = media.ToDictionary(
            item => item.MediaId);

        var features = new List<MediaFeatures>(
            catalog.Count);

        var remaining = MaxSavedLookups;

        var unavailable = new HashSet<string>();

        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!catalog.TryGetValue(id, out var item))
            {
                continue;
            }

            var feature = MapStoredFeatures(item);

            // Exclude unrelated media before making provider calls.
            if (normalizedMediaType is not null &&
                feature.MediaType != normalizedMediaType)
            {
                continue;
            }

            if (remaining > 0 &&
                !unavailable.Contains(feature.MediaType))
            {
                try
                {
                    // Enrich stored movie metadata.
                    if (item.Movie is { TmdbMovieId: > 0 } movie)
                    {
                        remaining--;

                        var details = await GetMovieDetailsAsync(
                            movie.TmdbMovieId,
                            cancellationToken);

                        if (details is not null)
                        {
                            feature = RecommendationContentMapper.Movie(
                                id,
                                details,
                                feature);
                        }
                    }

                    // Enrich stored TV metadata.
                    else if (item.TvShow is { TmdbTvId: > 0 } tv)
                    {
                        remaining--;

                        var details = await GetTvDetailsAsync(
                            tv.TmdbTvId,
                            cancellationToken);

                        if (details is not null)
                        {
                            feature = RecommendationContentMapper.Tv(
                                id,
                                details,
                                feature);
                        }
                    }

                    // Enrich stored book metadata.
                    else if (item.Book is { } book &&
                        !string.IsNullOrWhiteSpace(book.GoogleBooksId))
                    {
                        remaining--;

                        if (normalizedMediaType == "book")
                        {
                            // Retrieve full metadata for
                            // book-specific recommendations.
                            var details = await GetBookDetailsAsync(
                                book.GoogleBooksId,
                                cancellationToken);

                            if (details is not null)
                            {
                                feature = RecommendationContentMapper.Book(
                                    id,
                                    details,
                                    feature);
                            }
                        }
                        else
                        {
                            // Preserve existing author enrichment
                            // for mixed-media recommendations.
                            var authors = await ProviderCallGuard.RunAsync(
                                GoogleBooksConstants.PROVIDER_NAME,
                                () => _books.LookupRecommendationAuthorsAsync(
                                    book.GoogleBooksId,
                                    cancellationToken),
                                cancellationToken);

                            feature = feature with
                            {
                                Authors =
                                    RecommendationContentMapper.Names(
                                        authors)
                            };
                        }
                    }
                }
                catch (ProviderUnavailableException)
                {
                    // Don't spend the remaining budget retrying
                    // an unavailable media provider.
                    unavailable.Add(feature.MediaType);
                }
            }

            features.Add(feature);
        }

        return features;
    }

    // Retrieves recommendation features for all stored media.
    public async Task<IReadOnlyList<MediaFeatures>>
        GetAllMediaFeaturesAsync(
            CancellationToken cancellationToken = default)
    {
        var media = await CreateMediaQuery()
            .ToListAsync(cancellationToken);

        return media
            .Select(MapStoredFeatures)
            .ToArray();
    }

    // Maps database metadata into recommendation features.
    private static MediaFeatures MapStoredFeatures(Media media)
    {
        return MediaFeatureMapper.Map(
            media,
            genres: media.Movie?.Genres);
    }

    // Creates a read-only query containing media-specific metadata.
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