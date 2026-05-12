namespace DogBarkResponder.Core.Detection;

public sealed class BarkScoreSelector
{
    private readonly HashSet<string> _targetLabels;

    public BarkScoreSelector(IEnumerable<string> targetLabels)
    {
        _targetLabels = new HashSet<string>(
            targetLabels.Where(label => !string.IsNullOrWhiteSpace(label)),
            StringComparer.OrdinalIgnoreCase);
    }

    public DetectionResult Select(
        IReadOnlyList<string> labels,
        IReadOnlyList<float> scores,
        DateTimeOffset capturedAt,
        float threshold)
    {
        var bestLabel = string.Empty;
        var bestScore = 0f;
        var count = Math.Min(labels.Count, scores.Count);

        for (var index = 0; index < count; index++)
        {
            var label = labels[index];
            if (!_targetLabels.Contains(label) || scores[index] < bestScore)
            {
                continue;
            }

            bestLabel = label;
            bestScore = scores[index];
        }

        return bestScore >= threshold
            ? DetectionResult.Hit(bestLabel, bestScore, capturedAt)
            : DetectionResult.Miss(bestLabel, bestScore, capturedAt);
    }
}
