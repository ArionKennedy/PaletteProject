using Backend.Features.Users;
using Backend.Shared.Models;
using Palette.Api.Data;
using static Backend.Features.Users.CurrentUserEndpointHelpers;

namespace Backend.Features.Reviews;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var reviews = app.MapGroup("/api/me/reviews").RequireAuthorization();

        reviews.MapGet("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id =>
            {
                var review = await service.GetReview(id, type, externalId, ct);
                return review is null ? Results.NoContent() : Results.Ok(review);
            }, ct));

        reviews.MapPost("/{type}/{externalId}", (string type, string externalId, MediaReview request,
            PaletteDbContext db, UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users,
                async id => Results.Ok(await service.SaveReview(id, type, externalId, request, ct)), ct));

        reviews.MapDelete("/{type}/{externalId}", (string type, string externalId, PaletteDbContext db,
            UserService users, ReviewService service, CancellationToken ct) =>
            ForCurrentUser(db, users, async id =>
            {
                await service.DeleteReview(id, type, externalId, ct);
                return Results.Ok();
            }, ct));

        return app;
    }
}
