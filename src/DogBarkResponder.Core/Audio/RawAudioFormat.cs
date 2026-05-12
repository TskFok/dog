namespace DogBarkResponder.Core.Audio;

public readonly record struct RawAudioFormat(
    int SampleRate,
    int Channels,
    int BitsPerSample,
    SampleEncoding Encoding);
