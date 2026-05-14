using DogBarkResponder.Core.History;

namespace DogBarkResponder.Tests;

public sealed class TriggerHistoryStoreTests
{
    [Fact]
    public async Task LoadRecentReturnsEmptyWhenHistoryFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "trigger-history.jsonl");
        var store = new TriggerHistoryStore(path);

        var records = await store.LoadRecentAsync(limit: 200, CancellationToken.None);

        Assert.Empty(records);
    }

    [Fact]
    public async Task AppendCreatesHistoryFileWithJsonLine()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "trigger-history.jsonl");
        var store = new TriggerHistoryStore(path);
        var record = CreateRecord(DateTimeOffset.Parse("2026-05-14T10:00:00+08:00"), "Bark", 0.83f);

        await store.AppendAsync(record, CancellationToken.None);

        Assert.True(File.Exists(path));
        var records = await store.LoadRecentAsync(limit: 200, CancellationToken.None);
        var loaded = Assert.Single(records);
        Assert.Equal(record.TriggeredAt, loaded.TriggeredAt);
        Assert.Equal("Bark", loaded.Label);
        Assert.Equal(0.83f, loaded.Score);
        Assert.Equal("assets/response.wav", loaded.ResponseAudioPath);
        Assert.Equal("Microphone", loaded.InputDeviceName);
        Assert.Equal("Speakers", loaded.OutputDeviceName);
    }

    [Fact]
    public async Task LoadRecentReturnsNewestRecordsFirstAndHonorsLimit()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "trigger-history.jsonl");
        var store = new TriggerHistoryStore(path);

        await store.AppendAsync(CreateRecord(DateTimeOffset.Parse("2026-05-14T10:00:00+08:00"), "First", 0.7f), CancellationToken.None);
        await store.AppendAsync(CreateRecord(DateTimeOffset.Parse("2026-05-14T10:01:00+08:00"), "Second", 0.8f), CancellationToken.None);
        await store.AppendAsync(CreateRecord(DateTimeOffset.Parse("2026-05-14T10:02:00+08:00"), "Third", 0.9f), CancellationToken.None);

        var records = await store.LoadRecentAsync(limit: 2, CancellationToken.None);

        Assert.Equal(["Third", "Second"], records.Select(record => record.Label));
    }

    private static TriggerHistoryRecord CreateRecord(DateTimeOffset triggeredAt, string label, float score) =>
        new(
            TriggeredAt: triggeredAt,
            Label: label,
            Score: score,
            ResponseAudioPath: "assets/response.wav",
            InputDeviceName: "Microphone",
            OutputDeviceName: "Speakers");
}
