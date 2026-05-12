using DogBarkResponder.Core.Detection;

namespace DogBarkResponder.Tests;

public sealed class BarkScoreSelectorTests
{
    [Fact]
    public void SelectsHighestConfiguredDogLabelScore()
    {
        string[] labels = ["Speech", "Bark", "Bow-wow", "Doorbell"];
        float[] scores = [0.99f, 0.61f, 0.78f, 0.9f];
        var selector = new BarkScoreSelector(["bark", "bow-wow"]);

        var result = selector.Select(labels, scores, DateTimeOffset.UnixEpoch, threshold: 0.6f);

        Assert.True(result.IsHit);
        Assert.Equal("Bow-wow", result.Label);
        Assert.Equal(0.78f, result.Score);
    }

    [Fact]
    public void ReturnsMissWhenBestDogLabelIsBelowThreshold()
    {
        string[] labels = ["Speech", "Bark", "Bow-wow"];
        float[] scores = [0.9f, 0.4f, 0.59f];
        var selector = new BarkScoreSelector(["Bark", "Bow-wow"]);

        var result = selector.Select(labels, scores, DateTimeOffset.UnixEpoch, threshold: 0.6f);

        Assert.False(result.IsHit);
        Assert.Equal("Bow-wow", result.Label);
        Assert.Equal(0.59f, result.Score);
    }
}
