using System.Buffers.Binary;

namespace DogBarkResponder.Core.Audio;

public sealed class AudioPreprocessor : IAudioPreprocessor
{
    public float[] ConvertToMonoFloat(ReadOnlySpan<byte> audioData, RawAudioFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(format.SampleRate, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(format.Channels, 1);

        return format.Encoding switch
        {
            SampleEncoding.Pcm16 when format.BitsPerSample == 16 => ConvertPcm16ToMonoFloat(audioData, format.Channels),
            SampleEncoding.IeeeFloat32 when format.BitsPerSample == 32 => ConvertFloat32ToMonoFloat(audioData, format.Channels),
            _ => throw new NotSupportedException(
                $"Unsupported audio format: {format.Encoding}, {format.BitsPerSample} bits, {format.Channels} channels.")
        };
    }

    public float[] ResampleMono(ReadOnlySpan<float> monoSamples, int sourceSampleRate, int targetSampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceSampleRate, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetSampleRate, 1);

        if (monoSamples.IsEmpty)
        {
            return [];
        }

        if (sourceSampleRate == targetSampleRate)
        {
            return monoSamples.ToArray();
        }

        var targetLength = Math.Max(1, (int)Math.Round(monoSamples.Length * (double)targetSampleRate / sourceSampleRate));
        var resampled = new float[targetLength];
        var scale = sourceSampleRate / (double)targetSampleRate;

        for (var i = 0; i < resampled.Length; i++)
        {
            var sourcePosition = i * scale;
            var leftIndex = (int)Math.Floor(sourcePosition);
            var rightIndex = Math.Min(leftIndex + 1, monoSamples.Length - 1);
            var fraction = (float)(sourcePosition - leftIndex);

            resampled[i] = monoSamples[leftIndex] + ((monoSamples[rightIndex] - monoSamples[leftIndex]) * fraction);
        }

        return resampled;
    }

    public float[] ConvertAndResample(ReadOnlySpan<byte> audioData, RawAudioFormat format, int targetSampleRate)
    {
        var mono = ConvertToMonoFloat(audioData, format);
        return ResampleMono(mono, format.SampleRate, targetSampleRate);
    }

    private static float[] ConvertPcm16ToMonoFloat(ReadOnlySpan<byte> audioData, int channels)
    {
        const int bytesPerSample = sizeof(short);
        var frameSize = channels * bytesPerSample;
        var frameCount = audioData.Length / frameSize;
        var mono = new float[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            var frameOffset = frame * frameSize;

            for (var channel = 0; channel < channels; channel++)
            {
                var sampleOffset = frameOffset + (channel * bytesPerSample);
                var sample = BinaryPrimitives.ReadInt16LittleEndian(audioData.Slice(sampleOffset, bytesPerSample));
                sum += Math.Clamp(sample / 32768f, -1f, 1f);
            }

            mono[frame] = sum / channels;
        }

        return mono;
    }

    private static float[] ConvertFloat32ToMonoFloat(ReadOnlySpan<byte> audioData, int channels)
    {
        const int bytesPerSample = sizeof(float);
        var frameSize = channels * bytesPerSample;
        var frameCount = audioData.Length / frameSize;
        var mono = new float[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            var frameOffset = frame * frameSize;

            for (var channel = 0; channel < channels; channel++)
            {
                var sampleOffset = frameOffset + (channel * bytesPerSample);
                var bits = BinaryPrimitives.ReadInt32LittleEndian(audioData.Slice(sampleOffset, bytesPerSample));
                sum += Math.Clamp(BitConverter.Int32BitsToSingle(bits), -1f, 1f);
            }

            mono[frame] = sum / channels;
        }

        return mono;
    }
}
