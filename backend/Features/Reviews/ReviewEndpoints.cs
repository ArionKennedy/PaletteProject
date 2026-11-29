using Backend.Features.Users;
using Palette.Api.Data;
using static Backend.Features.Users.CurrentUserEndpointHelpers;

namespace Backend.Features.Reviews;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var reviews = app.MapGroup("/api/me/reviews").RequireAuthorization();
        var ratings = app.MapGroup("/api/me/ratings").RequireAuthorization();

        reviews.MapGet("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetReview(id, type, externalId, ct)), ct));

        reviews.MapPost("/{type}/{externalId}", (string type, string externalId, ReviewRequest request,
            PaletteDbContext db, UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users,
                async id => Results.Ok(await service.SaveReview(id, type, externalId, request, ct)), ct));

        reviews.MapDelete("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.DeleteReview(id, type, externalId, ct)), ct));

        ratings.MapGet("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.GetRating(id, type, externalId, ct)), ct));

        ratings.MapPost("/{type}/{externalId}", (string type, string externalId, RatingRequest request,
            PaletteDbContext db, UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users,
                async id => Results.Ok(await service.SaveRating(id, type, externalId, request, ct)), ct));

        ratings.MapDelete("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id => Results.Ok(await service.DeleteRating(id, type, externalId, ct)), ct));

        return app;
    }
}
