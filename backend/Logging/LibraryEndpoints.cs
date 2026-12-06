using Backend.Features.Users;
using Palette.Api.Data;
using static Backend.Features.Users.CurrentUserEndpointHelpers;

namespace Palette.Api.Logging;

public static class LibraryEndpoints
{
    public static IEndpointRouteBuilder MapLibrary(this IEndpointRouteBuilder app)
    {
        var library = app.MapGroup("/api/me/library").RequireAuthorization();

        library.MapGet("", (PaletteDbContext db, UserService users, LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetCounts(id, ct)), ct));

        library.MapGet("/previews", (PaletteDbContext db, UserService users, LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetPreviews(id, ct)), ct));

        library.MapGet("/{type}", (string type, int? page, string? sort, PaletteDbContext db, UserService users,
            LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetPage(id, type, page ?? 1, sort, ct)), ct));

        library.MapGet("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetSavedStatus(id, type, externalId, ct)), ct));

        library.MapPut("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.SetSavedStatus(id, type, externalId, true, ct)), ct));

        library.MapDelete("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, LibraryService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.SetSavedStatus(id, type, externalId, false, ct)), ct));

        return app;
    }
}
