namespace DogBarkResponder.Core.History;

public sealed record TriggerHistoryRecord(
    DateTimeOffset TriggeredAt,
    string Label,
    float Score,
    string ResponseAudioPath,
    string InputDeviceName,
    string OutputDeviceName);
