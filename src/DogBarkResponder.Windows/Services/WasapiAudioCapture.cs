using DogBarkResponder.Core.Audio;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DogBarkResponder.Windows.Services;

public sealed class WasapiAudioCapture : IAudioCapture, IDisposable
{
    private readonly MMDeviceEnumerator _deviceEnumerator = new();
    private WasapiCapture? _capture;

    public event EventHandler<RawAudioFrame>? FrameCaptured;

    public bool IsRunning => _capture is not null;

    public IReadOnlyList<AudioDeviceInfo> ListInputDevices()
    {
        var defaultDeviceId = TryGetDefaultInputDevice()?.ID;
        return _deviceEnumerator
            .EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)
            .Select(device => new AudioDeviceInfo(device.ID, device.FriendlyName, device.ID == defaultDeviceId))
            .ToArray();
    }

    public IReadOnlyList<AudioDeviceInfo> ListOutputDevices()
    {
        var defaultDeviceId = TryGetDefaultOutputDevice()?.ID;
        var devices = new List<AudioDeviceInfo>
        {
            new(string.Empty, "System default output", IsDefault: true)
        };

        devices.AddRange(_deviceEnumerator
            .EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .Select(device => new AudioDeviceInfo(
                device.ID,
                device.ID == defaultDeviceId ? $"{device.FriendlyName} (default)" : device.FriendlyName,
                device.ID == defaultDeviceId)));

        return devices;
    }

    public Task StartAsync(string? deviceId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_capture is not null)
        {
            return Task.CompletedTask;
        }

        var device = ResolveInputDevice(deviceId);
        _capture = new WasapiCapture(device);
        _capture.DataAvailable += Capture_DataAvailable;
        _capture.StartRecording();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_capture is null)
        {
            return Task.CompletedTask;
        }

        _capture.DataAvailable -= Capture_DataAvailable;
        _capture.StopRecording();
        _capture.Dispose();
        _capture = null;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        _capture?.Dispose();
        _deviceEnumerator.Dispose();
    }

    private void Capture_DataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_capture is null || e.BytesRecorded <= 0)
        {
            return;
        }

        var buffer = new byte[e.BytesRecorded];
        Buffer.BlockCopy(e.Buffer, 0, buffer, 0, e.BytesRecorded);
        var format = ToRawFormat(_capture.WaveFormat);
        FrameCaptured?.Invoke(this, new RawAudioFrame(buffer, e.BytesRecorded, format, DateTimeOffset.Now));
    }

    private MMDevice ResolveInputDevice(string? deviceId)
    {
        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            var match = _deviceEnumerator
                .EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)
                .FirstOrDefault(device => device.ID == deviceId);

            if (match is not null)
            {
                return match;
            }
        }

        return TryGetDefaultInputDevice()
            ?? throw new InvalidOperationException("No active input device was found.");
    }

    private MMDevice? TryGetDefaultInputDevice()
    {
        try
        {
            return _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
        }
        catch
        {
            return null;
        }
    }

    private MMDevice? TryGetDefaultOutputDevice()
    {
        try
        {
            return _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }
        catch
        {
            return null;
        }
    }

    private static RawAudioFormat ToRawFormat(WaveFormat waveFormat)
    {
        var encoding = waveFormat.Encoding == WaveFormatEncoding.IeeeFloat || waveFormat.BitsPerSample == 32
            ? SampleEncoding.IeeeFloat32
            : SampleEncoding.Pcm16;

        return new RawAudioFormat(waveFormat.SampleRate, waveFormat.Channels, waveFormat.BitsPerSample, encoding);
    }
}
