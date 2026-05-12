namespace DogBarkResponder.Core.Playback;

public interface IResponsePlayer
{
    bool IsPlaying { get; }

    Task PlayAsync(CancellationToken cancellationToken);
}
