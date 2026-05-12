namespace DogBarkResponder.Core.Detection;

public sealed record DetectionResult(bool IsHit, string Label, float Score, DateTimeOffset CapturedAt)
{
    public static DetectionResult Hit(string label, float score, DateTimeOffset capturedAt) =>
        new(IsHit: true, label, score, capturedAt);

    public static DetectionResult Miss(string label, float score, DateTimeOffset capturedAt) =>
        new(IsHit: false, label, score, capturedAt);
}
