using System.Text.Json;

namespace DogBarkResponder.Core.History;

public sealed class TriggerHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _path;

    public TriggerHistoryStore(string path)
    {
        _path = path;
    }

    public static string GetDefaultPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(root, "DogBarkResponder", "trigger-history.jsonl");
    }

    public async Task AppendAsync(TriggerHistoryRecord record, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var line = JsonSerializer.Serialize(record, JsonOptions) + Environment.NewLine;
        await File.AppendAllTextAsync(_path, line, cancellationToken);
    }

    public async Task<IReadOnlyList<TriggerHistoryRecord>> LoadRecentAsync(int limit, CancellationToken cancellationToken)
    {
        if (limit <= 0 || !File.Exists(_path))
        {
            return [];
        }

        var lines = await File.ReadAllLinesAsync(_path, cancellationToken);
        var records = new List<TriggerHistoryRecord>(capacity: Math.Min(lines.Length, limit));
        for (var index = lines.Length - 1; index >= 0 && records.Count < limit; index--)
        {
            var line = lines[index];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var record = JsonSerializer.Deserialize<TriggerHistoryRecord>(line, JsonOptions);
            if (record is not null)
            {
                records.Add(record);
            }
        }

        return records;
    }
}
