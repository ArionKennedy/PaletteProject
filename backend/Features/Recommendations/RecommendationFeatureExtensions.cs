
using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Features.Recommendations;

public static class RecommendationFeatureExtensions
{
    public static IServiceCollection AddRecommendationFeature(
        this IServiceCollection services)
    {
        // Shared recommendation data services.
        services.AddScoped<ReviewStatisticsService>();
        services.AddScoped<MediaMetadataService>();
        services.AddScoped<UserInteractionService>();
        services.AddScoped<SearchInteractionService>();

        // Movie candidate services.
        services.AddScoped<MovieCandidateDiscoveryService>();
        services.AddScoped<MovieCandidateFilterService>();

        // TV candidate services.
        services.AddScoped<TvCandidateDiscoveryService>();
        services.AddScoped<TvCandidateFilterService>();

        // Book candidate services.
        services.AddScoped<BookCandidateDiscoveryService>();
        services.AddScoped<BookCandidateFilterService>();

        // Recommendation orchestrators.
        services.AddScoped<RecommendationOrchestrator>();
        services.AddScoped<TvRecommendationOrchestrator>();
        services.AddScoped<BookRecommendationOrchestrator>();
        services.AddScoped<RecommendationProfileService>();

        return services;
    }
}
