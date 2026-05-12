using DogBarkResponder.Core.Playback;

namespace DogBarkResponder.Core.Detection;

public sealed class BarkDetectionEngine
{
    private readonly IBarkDetector _detector;
    private readonly IResponsePlayer _player;
    private readonly DetectionOptions _options;
    private DateTimeOffset? _lastPlaybackAt;
    private int _hitStreak;

    public BarkDetectionEngine(IBarkDetector detector, IResponsePlayer player, DetectionOptions options)
    {
        _detector = detector;
        _player = player;
        _options = options;
    }

    public async Task<BarkDetectionDecision> ProcessAsync(
        ReadOnlyMemory<float> samples,
        DateTimeOffset capturedAt,
        CancellationToken cancellationToken)
    {
        if (_player.IsPlaying)
        {
            _hitStreak = 0;
            return BarkDetectionDecision.Suppress("response audio is playing");
        }

        if (_lastPlaybackAt is not null && capturedAt - _lastPlaybackAt.Value < _options.Cooldown)
        {
            _hitStreak = 0;
            return BarkDetectionDecision.Suppress("cooldown is active");
        }

        var detection = await _detector.DetectAsync(samples, capturedAt, cancellationToken);
        if (detection.IsHit && detection.Score >= _options.Threshold)
        {
            _hitStreak++;
        }
        else
        {
            _hitStreak = 0;
        }

        if (_hitStreak < Math.Max(1, _options.MinConsecutiveHits))
        {
            return BarkDetectionDecision.FromDetection(detection, playbackTriggered: false, "waiting for consecutive hits");
        }

        await _player.PlayAsync(cancellationToken);
        _hitStreak = 0;
        _lastPlaybackAt = capturedAt;
        return BarkDetectionDecision.FromDetection(detection, playbackTriggered: true, "dog bark detected");
    }
}
