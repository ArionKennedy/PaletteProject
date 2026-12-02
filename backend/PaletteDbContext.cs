
using Microsoft.EntityFrameworkCore;
using Palette.Api.Models;

namespace Palette.Api.Data;

public class PaletteDbContext : DbContext
{
    public PaletteDbContext(DbContextOptions<PaletteDbContext> options)
        : base(options)
    {
    }

    // Entity tables
    public DbSet<User> Users => Set<User>();
    public DbSet<Media> Media => Set<Media>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<TvShow> TvShows => Set<TvShow>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<UserMediaLog> UserMediaLogs => Set<UserMediaLog>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionItem> CollectionItems => Set<CollectionItem>();
    public DbSet<SearchInteraction> SearchInteractions => Set<SearchInteraction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Users
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("USERS");
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.ClerkId).IsUnique();
        });

        // Media
        modelBuilder.Entity<Media>(entity =>
        {
            entity.ToTable("MEDIA");
            entity.Property(m => m.MediaType)
                .HasConversion<string>();
        });

        // Movies
        modelBuilder.Entity<Movie>(entity =>
        {
            entity.ToTable("MOVIES");

            entity.HasIndex(m => m.TmdbMovieId).IsUnique();

            entity.HasOne(m => m.Media)
                .WithOne(m => m.Movie)
                .HasForeignKey<Movie>(m => m.MediaId);
        });

        // TV Shows
        modelBuilder.Entity<TvShow>(entity =>
        {
            entity.ToTable("TV_SHOWS");

            entity.HasIndex(t => t.TmdbTvId).IsUnique();

            entity.HasOne(t => t.Media)
                .WithOne(m => m.TvShow)
                .HasForeignKey<TvShow>(t => t.MediaId);
        });

        // Books
        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("BOOKS");

            entity.HasIndex(b => b.GoogleBooksId).IsUnique();

            entity.HasOne(b => b.Media)
                .WithOne(m => m.Book)
                .HasForeignKey<Book>(b => b.MediaId);
        });

        // Games
        modelBuilder.Entity<Game>(entity =>
        {
            entity.ToTable("GAMES");

            entity.HasIndex(g => g.IgdbGameId).IsUnique();

            entity.HasOne(g => g.Media)
                .WithOne(m => m.Game)
                .HasForeignKey<Game>(g => g.MediaId);
        });

        // UserMediaLogs
        modelBuilder.Entity<UserMediaLog>(entity =>
        {
            entity.ToTable("USER_MEDIA_LOGS");

            entity.HasOne(u => u.User)
                .WithMany()
                .HasForeignKey(u => u.UserId);

            entity.HasOne(u => u.Media)
                .WithMany()
                .HasForeignKey(u => u.MediaId);
        });

        // Reviews
        modelBuilder.Entity<Review>(entity =>
        {
            entity.ToTable("REVIEWS");
            entity.HasIndex(r => new { r.UserId, r.MediaId }).IsUnique();

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId);

            entity.HasOne(r => r.Media)
                .WithMany()
                .HasForeignKey(r => r.MediaId);
        });

        // Collections
        modelBuilder.Entity<Collection>(entity =>
        {
            entity.ToTable("COLLECTIONS");

            entity.HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId);
        });

        // Collection Items
        modelBuilder.Entity<CollectionItem>(entity =>
        {
            entity.ToTable("COLLECTION_ITEMS");

            entity.HasKey(ci => new { ci.CollectionId, ci.MediaId });

            entity.HasOne(ci => ci.Collection)
                .WithMany()
                .HasForeignKey(ci => ci.CollectionId);

            entity.HasOne(ci => ci.Media)
                .WithMany()
                .HasForeignKey(ci => ci.MediaId);
        });

        // Search Interactions
        modelBuilder.Entity<SearchInteraction>(entity =>
        {
            entity.ToTable("SEARCH_INTERACTIONS");

            entity.Property(interaction => interaction.Type)
                .HasConversion<string>();

            entity.HasOne(interaction => interaction.User)
                .WithMany()
                .HasForeignKey(interaction => interaction.UserId);

            entity.HasIndex(interaction => new
            {
                interaction.UserId,
                interaction.MediaType,
                interaction.ExternalId,
                interaction.Type
            });
        });
    }
}