namespace DogBarkResponder.Core.Audio;

public interface IAudioCapture : IAsyncDisposable
{
    event EventHandler<RawAudioFrame>? FrameCaptured;

    bool IsRunning { get; }

    IReadOnlyList<AudioDeviceInfo> ListInputDevices();

    Task StartAsync(string? deviceId, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
