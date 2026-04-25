using System.Text.Json;
using System.Text;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class TableDetectService
{
    public List<TableDetectRule> Rules { get; } = new();

    public TableDetectService(IEnumerable<TableDetectRule>? rules = null)
    {
        if (rules is not null)
            Rules.AddRange(rules);
    }

    public static TableDetectService FromJsonFile(string path)
    {
        if (!File.Exists(path))
            return new TableDetectService(DefaultRules());

        var config = JsonSerializer.Deserialize<TableDetectConfig>(File.ReadAllText(path, Encoding.UTF8), JsonOptions()) ?? new();
        return new TableDetectService(config.TableDetectRules.Count == 0 ? DefaultRules() : config.TableDetectRules);
    }

    public string DetectTableKey(string filePath, string? rowNodeName = null)
    {
        var fileName = Path.GetFileName(filePath);
        var byFile = Rules.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.FileNameContains) && fileName.Contains(r.FileNameContains, StringComparison.OrdinalIgnoreCase));
        if (byFile is not null)
            return byFile.TableKey;

        var byNode = Rules.FirstOrDefault(r => !string.IsNullOrWhiteSpace(rowNodeName) && string.Equals(r.RowNodeName, rowNodeName, StringComparison.Ordinal));
        return byNode?.TableKey ?? Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
    }

    public static List<TableDetectRule> DefaultRules() =>
    [
        new() { TableKey = "goods", FileNameContains = "goods", RowNodeName = "Item" },
        new() { TableKey = "outfitstar", FileNameContains = "outfitstar", RowNodeName = "OutFitStar" },
        new() { TableKey = "outfit", FileNameContains = "outfit", RowNodeName = "DuiHuan" }
    ];

    private static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
}
