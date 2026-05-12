namespace DogBarkResponder.Core.Audio;

public sealed record RawAudioFrame(byte[] Buffer, int BytesRecorded, RawAudioFormat Format, DateTimeOffset CapturedAt)
{
    public ReadOnlySpan<byte> Data => Buffer.AsSpan(0, BytesRecorded);
}
