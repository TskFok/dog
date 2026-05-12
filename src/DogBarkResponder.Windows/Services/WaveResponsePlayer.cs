using System.IO;
using DogBarkResponder.Core.Playback;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DogBarkResponder.Windows.Services;

public sealed class WaveResponsePlayer : IResponsePlayer
{
    private readonly string _audioPath;
    private readonly string? _outputDeviceId;
    private readonly object _gate = new();
    private bool _isPlaying;

    public WaveResponsePlayer(string audioPath, string? outputDeviceId)
    {
        _audioPath = Path.IsPathRooted(audioPath)
            ? audioPath
            : Path.Combine(AppContext.BaseDirectory, audioPath);
        _outputDeviceId = outputDeviceId;
    }

    public bool IsPlaying
    {
        get
        {
            lock (_gate)
            {
                return _isPlaying;
            }
        }
    }

    public async Task PlayAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_isPlaying)
            {
                return;
            }

            _isPlaying = true;
        }

        try
        {
            if (!File.Exists(_audioPath))
            {
                throw new FileNotFoundException("Response audio file was not found.", _audioPath);
            }

            using var reader = new AudioFileReader(_audioPath);
            using var output = CreateOutputDevice();
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            output.PlaybackStopped += (_, args) =>
            {
                if (args.Exception is not null)
                {
                    stopped.TrySetException(args.Exception);
                }
                else
                {
                    stopped.TrySetResult();
                }
            };

            output.Init(reader);
            output.Play();
            await stopped.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            lock (_gate)
            {
                _isPlaying = false;
            }
        }
    }

    private IWavePlayer CreateOutputDevice()
    {
        var device = ResolveOutputDevice();
        return device is null
            ? new WaveOutEvent()
            : new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: false, latency: 100);
    }

    private MMDevice? ResolveOutputDevice()
    {
        if (string.IsNullOrWhiteSpace(_outputDeviceId))
        {
            return null;
        }

        using var enumerator = new MMDeviceEnumerator();
        return enumerator
            .EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .FirstOrDefault(device => device.ID == _outputDeviceId);
    }
}
