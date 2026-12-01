using Backend.Features.Recommendations.Data;
using Backend.Features.Recommendations.Discovery;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Features.Recommendations;

public static class RecommendationFeatureExtensions
{
    public static IServiceCollection AddRecommendationFeature(
        this IServiceCollection services)
    {
        // Shared recommendation services.
        services.AddScoped<ReviewStatisticsService>();
        services.AddScoped<MediaMetadataService>();
        services.AddScoped<UserInteractionService>();
        services.AddScoped<SearchInteractionService>();
        services.AddScoped<RecommendationProfileService>();
        services.AddScoped<RecommendationCandidateFilterService>();
        
        // Candidate discovery services.
        services.AddScoped<MovieCandidateDiscoveryService>();
        services.AddScoped<TvCandidateDiscoveryService>();
        services.AddScoped<BookCandidateDiscoveryService>();

        // Recommendation orchestrators.
        services.AddScoped<RecommendationOrchestrator>();
        services.AddScoped<TvRecommendationOrchestrator>();
        services.AddScoped<BookRecommendationOrchestrator>();

        return services;
    }
}