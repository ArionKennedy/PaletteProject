namespace Backend.Features.Reviews;

public static class ReviewServiceCollectionExtensions
{
    public static IServiceCollection AddReviewFeature(this IServiceCollection services)
    {
        services.AddScoped<ReviewService>();

        return services;
    }
}
