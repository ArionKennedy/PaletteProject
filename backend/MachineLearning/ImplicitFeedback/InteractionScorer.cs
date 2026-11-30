
using System;
using System.Collections.Generic;
using System.Linq;
using Palette.Api.MachineLearning.ContentBased;

namespace Palette.Api.MachineLearning.ImplicitFeedback;

public sealed class InteractionScorer
{
    private const double HalfLifeDays = 90;
    private readonly InteractionWeights _weights;
    private readonly DateTimeOffset _asOf;

    // Creates an interaction scorer with validated weights.
    public InteractionScorer(InteractionWeights? weights = null, DateTimeOffset? asOf = null)
    {
        _weights = weights ?? new InteractionWeights();
        _asOf = asOf ?? DateTimeOffset.UtcNow;

        ValidateWeights(_weights);
    }

    // Returns the configured weight for an interaction type.
    public float GetWeight(InteractionType type)
    {
        return type switch
        {
            InteractionType.Search => _weights.Search,

            InteractionType.SearchSelection =>
                _weights.SearchSelection,

            InteractionType.Stored => _weights.Stored,

            InteractionType.Completed => _weights.Completed,

            InteractionType.PositiveReview =>
                _weights.PositiveReview,

            _ => throw new ArgumentOutOfRangeException(
                nameof(type), type, "Unknown interaction type.")
        };
    }

    public float GetWeight(InteractionType type, DateTimeOffset occurredAt)
    {
        double ageDays = Math.Max(0, (_asOf - occurredAt).TotalDays);
        return (float)(GetWeight(type) * Math.Pow(0.5, ageDays / HalfLifeDays));
    }

    // Sums each user's interactions once per media and type, omitting other users
    // and interaction types with zero weight.
    public IReadOnlyDictionary<Guid, float> Score(
        Guid userId,
        IReadOnlyList<UserInteraction> interactions)
    {
        ArgumentNullException.ThrowIfNull(interactions);

        var mediaScores = new Dictionary<Guid, float>();

        var latest = new Dictionary<(Guid MediaId, InteractionType Type), DateTimeOffset>();

        foreach (var interaction in interactions)
        {
            ArgumentNullException.ThrowIfNull(interaction);

            if (interaction.UserId != userId)
            {
                continue;
            }

            var key = (interaction.MediaId, interaction.Type);
            if (!latest.TryGetValue(key, out var previous) || previous < interaction.OccurredAt)
            {
                latest[key] = interaction.OccurredAt;
            }
        }

        foreach (var (key, timestamp) in latest)
        {
            float weight = GetWeight(key.Type, timestamp);

            if (weight == 0f)
            {
                continue;
            }

            float updatedScore =
                mediaScores.GetValueOrDefault(
                    key.MediaId) + weight;

            if (!float.IsFinite(updatedScore))
            {
                throw new OverflowException(
                    "Accumulated interaction weight is too large.");
            }

            mediaScores[key.MediaId] = updatedScore;
        }

        return new System.Collections.ObjectModel
            .ReadOnlyDictionary<Guid, float>(mediaScores);
    }

    // Attaches media features to scored interactions when the features are available.
    public IReadOnlyList<WeightedMediaInteraction>
        BuildWeightedInteractions(
            Guid userId,
            IReadOnlyList<UserInteraction> interactions,
            IReadOnlyDictionary<Guid, MediaFeatures> mediaFeatures)
    {
        ArgumentNullException.ThrowIfNull(mediaFeatures);

        var scores = Score(userId, interactions);

        var result = new List<WeightedMediaInteraction>();

        foreach (var entry in scores)
        {
            if (!mediaFeatures.TryGetValue(
                entry.Key, out var media))
            {
                continue;
            }

            ArgumentNullException.ThrowIfNull(media);

            if (media.MediaId != entry.Key)
            {
                throw new ArgumentException(
                    "Media identifiers must match dictionary keys.",
                    nameof(mediaFeatures));
            }

            result.Add(new WeightedMediaInteraction(
                media,
                entry.Value));
        }

        return result.AsReadOnly();
    }

    // Rejects invalid weights and configurations with no positive weight.
    private static void ValidateWeights(
        InteractionWeights weights)
    {
        float[] values =
        {
            weights.Search,
            weights.SearchSelection,
            weights.Stored,
            weights.Completed,
            weights.PositiveReview
        };

        foreach (float weight in values)
        {
            if (!float.IsFinite(weight) || weight < 0f)
            {
                throw new ArgumentException(
                    "Interaction weights must be finite and non-negative.",
                    nameof(weights));
            }
        }

        if (!values.Any(weight => weight > 0f))
        {
            throw new ArgumentException(
                "At least one interaction weight must be positive.",
                nameof(weights));
        }
    }
}
