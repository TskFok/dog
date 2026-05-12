using DogBarkResponder.Core.Detection;

namespace DogBarkResponder.Core.Configuration;

public sealed class AppSettings
{
    public AudioOptions Audio { get; set; } = new();

    public DetectionOptions Detection { get; set; } = new();
}
