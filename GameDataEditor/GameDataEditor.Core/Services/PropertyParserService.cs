using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class PropertyParserService
{
    public List<PropertyEntry> Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new();

        return raw.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part =>
            {
                var pieces = part.Split(',', 2, StringSplitOptions.TrimEntries);
                return new PropertyEntry { Key = pieces.ElementAtOrDefault(0) ?? string.Empty, Value = pieces.ElementAtOrDefault(1) ?? string.Empty };
            })
            .ToList();
    }

    public string Build(List<PropertyEntry> entries) =>
        string.Join("|", entries.Where(e => !string.IsNullOrWhiteSpace(e.Key)).Select(e => $"{e.Key},{e.Value}"));

    public bool IsValid(string raw, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return true;

        foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pieces = part.Split(',', StringSplitOptions.TrimEntries);
            if (pieces.Length != 2 || string.IsNullOrWhiteSpace(pieces[0]) || string.IsNullOrWhiteSpace(pieces[1]))
            {
                error = $"片段 `{part}` 不是 key,value 格式";
                return false;
            }
        }

        return true;
    }
}
