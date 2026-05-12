namespace DogBarkResponder.Core.Detection;

public static class YamNetClassMap
{
    public static string[] LoadLabels(string path)
    {
        var indexedLabels = new SortedDictionary<int, string>();

        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = ParseCsvLine(line);
            if (fields.Count < 2 || !int.TryParse(fields[0], out var index))
            {
                continue;
            }

            indexedLabels[index] = fields[^1];
        }

        if (indexedLabels.Count == 0)
        {
            throw new InvalidOperationException($"No labels were found in class map: {path}");
        }

        var labels = new string[indexedLabels.Keys.Max() + 1];
        foreach (var (index, label) in indexedLabels)
        {
            labels[index] = label;
        }

        return labels.Select(label => label ?? string.Empty).ToArray();
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new List<char>();
        var inQuotes = false;

        for (var index = 0; index < line.Length; index++)
        {
            var c = line[index];
            if (c == '"')
            {
                if (inQuotes && index + 1 < line.Length && line[index + 1] == '"')
                {
                    current.Add('"');
                    index++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(new string(current.ToArray()));
                current.Clear();
            }
            else
            {
                current.Add(c);
            }
        }

        fields.Add(new string(current.ToArray()));
        return fields;
    }
}
