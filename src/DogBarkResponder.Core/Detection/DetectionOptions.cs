namespace DogBarkResponder.Core.Detection;

public sealed class DetectionOptions
{
    public float Threshold { get; set; } = 0.6f;

    public TimeSpan Cooldown { get; set; } = TimeSpan.FromSeconds(5);

    public int MinConsecutiveHits { get; set; } = 2;

    public int WindowSampleRate { get; set; } = 16_000;

    public int WindowSampleCount { get; set; } = 16_000;

    public TimeSpan DetectionInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    public string[] TargetLabels { get; set; } =
    [
        "Dog",
        "Bark",
        "Yip",
        "Howl",
        "Bow-wow",
        "Growling",
        "Whimper (dog)"
    ];
}
