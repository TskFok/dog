using DogBarkResponder.Core.Audio;

namespace DogBarkResponder.Tests;

public sealed class AudioPreprocessorTests
{
    [Fact]
    public void FloatRingBufferPadsMissingSamplesAndKeepsLatestWindow()
    {
        var buffer = new FloatRingBuffer(capacity: 5);

        buffer.Write([1f, 2f, 3f]);

        Assert.Equal([0f, 0f, 1f, 2f, 3f], buffer.ReadLatest(5));

        buffer.Write([4f, 5f, 6f, 7f]);

        Assert.Equal([3f, 4f, 5f, 6f, 7f], buffer.ReadLatest(5));
    }

    [Fact]
    public void ConvertsPcm16StereoToMonoFloat()
    {
        var processor = new AudioPreprocessor();
        var format = new RawAudioFormat(
            SampleRate: 48_000,
            Channels: 2,
            BitsPerSample: 16,
            Encoding: SampleEncoding.Pcm16);
        short[] samples =
        [
            short.MaxValue, 0,
            short.MinValue, 0
        ];
        var bytes = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);

        var mono = processor.ConvertToMonoFloat(bytes, format);

        Assert.Equal(2, mono.Length);
        Assert.InRange(mono[0], 0.49f, 0.51f);
        Assert.InRange(mono[1], -0.51f, -0.49f);
    }

    [Fact]
    public void ResamplesMonoAudioToSixteenKilohertz()
    {
        var processor = new AudioPreprocessor();
        var source = Enumerable.Range(0, 48_000)
            .Select(index => index / 48_000f)
            .ToArray();

        var resampled = processor.ResampleMono(source, sourceSampleRate: 48_000, targetSampleRate: 16_000);

        Assert.Equal(16_000, resampled.Length);
        Assert.Equal(0f, resampled[0], precision: 6);
        Assert.InRange(resampled[^1], 0.99f, 1f);
    }
}
