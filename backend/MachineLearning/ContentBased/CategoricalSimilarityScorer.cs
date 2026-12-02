using System;
using System.Collections.Generic;
using System.Linq;

namespace Palette.Api.MachineLearning.ContentBased;

public static class CategoricalSimilarityScorer
{
    // Scores weighted preferences against normalized candidate features.
    public static float Score(
        IReadOnlyDictionary<string, float> preferences,
        IReadOnlyList<string> features)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(features);

        var normalizedPreferences =
            new Dictionary<string, double>(
                StringComparer.OrdinalIgnoreCase);

        foreach (var preference in preferences)
        {
            if (!float.IsFinite(preference.Value)
                || preference.Value < 0f)
            {
                throw new ArgumentException(
                    "Preference weights must be finite and non-negative.");
            }

            if (string.IsNullOrWhiteSpace(preference.Key))
            {
                continue;
            }

            string key = preference.Key.Trim();

            normalizedPreferences[key] =
                normalizedPreferences.GetValueOrDefault(key)
                + preference.Value;
        }

        var featureSet = new HashSet<string>(
            features
                .Where(feature =>
                    !string.IsNullOrWhiteSpace(feature))
                .Select(feature => feature.Trim()),
            StringComparer.OrdinalIgnoreCase);

        // The candidate is a binary vector, so its squared norm is its size.
        double normSquared = 0, dot = 0;
        foreach (var (feature, weight) in normalizedPreferences)
        {
            normSquared += weight * weight;
            if (featureSet.Contains(feature)) dot += weight;
        }

        if (normSquared == 0 || featureSet.Count == 0) return 0f;
        return (float)Math.Clamp(dot / Math.Sqrt(normSquared * featureSet.Count), 0d, 1d);
    }
}