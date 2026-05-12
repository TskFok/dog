namespace DogBarkResponder.Core.Configuration;

public sealed class AudioOptions
{
    public string? InputDeviceId { get; set; }

    public string? OutputDeviceId { get; set; }

    public string ResponseAudioPath { get; set; } = "assets/response.wav";
}
