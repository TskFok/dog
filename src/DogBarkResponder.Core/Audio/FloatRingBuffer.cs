namespace DogBarkResponder.Core.Audio;

public sealed class FloatRingBuffer
{
    private readonly float[] _buffer;
    private long _totalWritten;
    private int _writeIndex;

    public FloatRingBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _buffer = new float[capacity];
    }

    public int Capacity => _buffer.Length;

    public void Write(ReadOnlySpan<float> samples)
    {
        foreach (var sample in samples)
        {
            _buffer[_writeIndex] = sample;
            _writeIndex = (_writeIndex + 1) % _buffer.Length;
            _totalWritten++;
        }
    }

    public float[] ReadLatest(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var result = new float[count];
        if (count == 0)
        {
            return result;
        }

        var available = (int)Math.Min(_totalWritten, _buffer.Length);
        var samplesToCopy = Math.Min(count, available);
        var resultOffset = count - samplesToCopy;
        var firstSampleNumber = _totalWritten - samplesToCopy;

        for (var i = 0; i < samplesToCopy; i++)
        {
            var bufferIndex = (int)((firstSampleNumber + i) % _buffer.Length);
            result[resultOffset + i] = _buffer[bufferIndex];
        }

        return result;
    }

    public void Clear()
    {
        Array.Clear(_buffer);
        _totalWritten = 0;
        _writeIndex = 0;
    }
}
