namespace DogBarkResponder.Core.Detection;

public interface IBarkDetector
{
    ValueTask<DetectionResult> DetectAsync(
        ReadOnlyMemory<float> samples,
        DateTimeOffset capturedAt,
        CancellationToken cancellationToken);
}
