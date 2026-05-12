namespace DogBarkResponder.Core.Audio;

public interface IAudioPreprocessor
{
    float[] ConvertToMonoFloat(ReadOnlySpan<byte> audioData, RawAudioFormat format);

    float[] ResampleMono(ReadOnlySpan<float> monoSamples, int sourceSampleRate, int targetSampleRate);

    float[] ConvertAndResample(ReadOnlySpan<byte> audioData, RawAudioFormat format, int targetSampleRate);
}
