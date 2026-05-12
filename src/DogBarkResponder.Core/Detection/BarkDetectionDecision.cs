namespace DogBarkResponder.Core.Detection;

public sealed record BarkDetectionDecision(
    DetectionResult? Detection,
    bool PlaybackTriggered,
    bool Suppressed,
    string Reason)
{
    public static BarkDetectionDecision FromDetection(DetectionResult detection, bool playbackTriggered, string reason) =>
        new(detection, playbackTriggered, Suppressed: false, reason);

    public static BarkDetectionDecision Suppress(string reason) =>
        new(Detection: null, PlaybackTriggered: false, Suppressed: true, reason);
}
