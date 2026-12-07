
using Backend.Features.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Recommendations.Endpoints;

public static class RecommendationEndpoints
{
    public static IEndpointRouteBuilder MapRecommendationEndpoints(
        this IEndpointRouteBuilder app)
    {
        MapRecommendation<RecommendationOrchestrator, RecommendedMovie>(
            app,
            "/api/recommendations/movies",
            (orchestrator, userId, limit, token) =>
                orchestrator.RecommendMoviesAsync(userId, limit, token));

        MapRecommendation<TvRecommendationOrchestrator, RecommendedTv>(
            app,
            "/api/recommendations/tv",
            (orchestrator, userId, limit, token) =>
                orchestrator.RecommendTvAsync(userId, limit, token));

        MapRecommendation<BookRecommendationOrchestrator, RecommendedBook>(
            app,
            "/api/recommendations/books",
            (orchestrator, userId, limit, token) =>
                orchestrator.RecommendBooksAsync(userId, limit, token));

        MapRecommendation<VideoGameRecommendationOrchestrator, RecommendedVideoGame>(
            app,
            "/api/recommendations/games",
            (orchestrator, userId, limit, token) =>
                orchestrator.RecommendVideoGamesAsync(
                    userId, limit, token));

        return app;
    }

    private static void MapRecommendation<TOrchestrator, TResult>(
        IEndpointRouteBuilder app,
        string route,
        Func<TOrchestrator, Guid, int, CancellationToken,
            Task<IReadOnlyList<TResult>>> recommend)
        where TOrchestrator : class
    {
        app.MapGet(route,
            (
                int? limit,
                [FromServices] UserService userService,
                [FromServices] PaletteDbContext dbContext,
                [FromServices] TOrchestrator orchestrator,
                CancellationToken cancellationToken
            ) => GetRecommendationsAsync(
                limit,
                userService,
                dbContext,
                (userId, requestedLimit, token) =>
                    recommend(orchestrator, userId, requestedLimit, token),
                cancellationToken))
            .WithTags("Recommendations")
            .RequireAuthorization()
            .Produces<IReadOnlyList<TResult>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway);
    }

    private static async Task<IResult> GetRecommendationsAsync<TResult>(
        int? limit,
        UserService userService,
        PaletteDbContext dbContext,
        Func<Guid, int, CancellationToken,
            Task<IReadOnlyList<TResult>>> recommend,
        CancellationToken cancellationToken)
    {
        int requestedLimit = limit ?? 20;

        if (requestedLimit < 1 || requestedLimit > 50)
        {
            return Results.BadRequest(new
            {
                error = "Limit must be between 1 and 50."
            });
        }

        var clerkId = userService.GetCurrentClerkId();

        if (string.IsNullOrWhiteSpace(clerkId))
            return Results.Unauthorized();

        var userId = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.ClerkId == clerkId)
            .Select(user => (Guid?)user.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (userId is null)
        {
            return Results.NotFound(new
            {
                error = "Authenticated user was not found."
            });
        }

        var recommendations = await recommend(
            userId.Value,
            requestedLimit,
            cancellationToken);

        return Results.Ok(recommendations);
    }
}