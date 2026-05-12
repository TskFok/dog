using DogBarkResponder.Core.Detection;
using DogBarkResponder.Core.Playback;

namespace DogBarkResponder.Tests;

public sealed class BarkDetectionEngineTests
{
    [Fact]
    public async Task RequiresConsecutiveHitsBeforePlayback()
    {
        var detector = new QueueDetector(
            DetectionResult.Hit("Bark", 0.8f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.82f, DateTimeOffset.UnixEpoch));
        var player = new RecordingResponsePlayer();
        var engine = new BarkDetectionEngine(
            detector,
            player,
            new DetectionOptions { Threshold = 0.6f, MinConsecutiveHits = 2, Cooldown = TimeSpan.FromSeconds(5) });

        var first = await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch, CancellationToken.None);
        var second = await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddMilliseconds(500), CancellationToken.None);

        Assert.False(first.PlaybackTriggered);
        Assert.True(second.PlaybackTriggered);
        Assert.Equal(1, player.PlayCount);
    }

    [Fact]
    public async Task ResetsHitStreakAfterMiss()
    {
        var detector = new QueueDetector(
            DetectionResult.Hit("Bark", 0.8f, DateTimeOffset.UnixEpoch),
            DetectionResult.Miss("Speech", 0.2f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bow-wow", 0.75f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.76f, DateTimeOffset.UnixEpoch));
        var player = new RecordingResponsePlayer();
        var engine = new BarkDetectionEngine(
            detector,
            player,
            new DetectionOptions { Threshold = 0.6f, MinConsecutiveHits = 2, Cooldown = TimeSpan.FromSeconds(5) });

        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch, CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddMilliseconds(500), CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(1), CancellationToken.None);
        var fourth = await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(1.5), CancellationToken.None);

        Assert.True(fourth.PlaybackTriggered);
        Assert.Equal(1, player.PlayCount);
    }

    [Fact]
    public async Task SuppressesPlaybackDuringCooldown()
    {
        var detector = new QueueDetector(
            DetectionResult.Hit("Bark", 0.8f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.81f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.82f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.83f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.84f, DateTimeOffset.UnixEpoch),
            DetectionResult.Hit("Bark", 0.85f, DateTimeOffset.UnixEpoch));
        var player = new RecordingResponsePlayer();
        var engine = new BarkDetectionEngine(
            detector,
            player,
            new DetectionOptions { Threshold = 0.6f, MinConsecutiveHits = 2, Cooldown = TimeSpan.FromSeconds(5) });

        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch, CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddMilliseconds(500), CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(1), CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(1.5), CancellationToken.None);
        await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(6), CancellationToken.None);
        var afterCooldown = await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch.AddSeconds(6.5), CancellationToken.None);

        Assert.True(afterCooldown.PlaybackTriggered);
        Assert.Equal(2, player.PlayCount);
    }

    [Fact]
    public async Task SkipsDetectionWhileResponseAudioIsPlaying()
    {
        var detector = new QueueDetector(DetectionResult.Hit("Bark", 0.9f, DateTimeOffset.UnixEpoch));
        var player = new RecordingResponsePlayer { IsPlaying = true };
        var engine = new BarkDetectionEngine(detector, player, new DetectionOptions());

        var decision = await engine.ProcessAsync(new float[] { 0.1f }, DateTimeOffset.UnixEpoch, CancellationToken.None);

        Assert.True(decision.Suppressed);
        Assert.Equal(0, detector.CallCount);
        Assert.Equal(0, player.PlayCount);
    }

    private sealed class QueueDetector(params DetectionResult[] results) : IBarkDetector
    {
        private readonly Queue<DetectionResult> _results = new(results);

        public int CallCount { get; private set; }

        public ValueTask<DetectionResult> DetectAsync(
            ReadOnlyMemory<float> samples,
            DateTimeOffset capturedAt,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(_results.Dequeue() with { CapturedAt = capturedAt });
        }
    }

    private sealed class RecordingResponsePlayer : IResponsePlayer
    {
        public bool IsPlaying { get; set; }

        public int PlayCount { get; private set; }

        public Task PlayAsync(CancellationToken cancellationToken)
        {
            PlayCount++;
            return Task.CompletedTask;
        }
    }
}
