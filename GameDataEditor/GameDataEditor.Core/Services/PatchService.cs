using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class PatchService
{
    private readonly SingleLineXmlParser _parser = new();

    public PatchFragment BuildPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation)
    {
        var patchName = BuildPatchName(task, operation);
        var rows = LocateRows(table.FilePath, patchName, GetInt(task, operation.StartLineInputKey), GetInt(task, operation.EndLineInputKey));

        foreach (var row in rows)
        {
            foreach (var mapping in task.Template?.ExcelMappings.Where(m => m.TargetTable == operation.TableKey && !string.IsNullOrWhiteSpace(m.TargetField)) ?? Enumerable.Empty<ExcelMapping>())
            {
                var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
                if (task.Inputs.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
                    row.Set(mapping.TargetField, value);
            }
        }

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            StartLine = GetInt(task, operation.StartLineInputKey),
            EndLine = GetInt(task, operation.EndLineInputKey),
            Rows = rows
        };
    }

    public List<XmlRow> LocateRows(string filePath, string patchName, int? startLine, int? endLine)
    {
        var lines = File.ReadLines(filePath).ToList();
        var begin = lines.FindIndex(l => l.Contains($"BEGIN_PATCH {patchName}", StringComparison.Ordinal));
        var end = begin >= 0 ? lines.FindIndex(begin + 1, l => l.Contains($"END_PATCH {patchName}", StringComparison.Ordinal)) : -1;

        if (begin >= 0 && end > begin)
            return ParseRange(lines, begin + 1, end - 1);

        if (startLine.HasValue && endLine.HasValue && startLine.Value > 0 && endLine.Value >= startLine.Value)
            return ParseRange(lines, startLine.Value - 1, endLine.Value - 1);

        return new();
    }

    private List<XmlRow> ParseRange(List<string> lines, int startIndex, int endIndex)
    {
        var rows = new List<XmlRow>();
        for (var i = Math.Max(0, startIndex); i <= Math.Min(lines.Count - 1, endIndex); i++)
        {
            if (_parser.TryParse(lines[i], out var row))
            {
                row.SourceLineNumber = i + 1;
                rows.Add(row);
            }
        }

        return rows;
    }

    private static string BuildPatchName(GenerationTask task, TableOperationRule operation)
    {
        var name = GetInput(task, operation.PatchNameInputKey, "patchName");
        var module = GetInput(task, operation.PatchModuleInputKey, "patchModule");
        return string.IsNullOrWhiteSpace(module) ? name : $"{name}_{module}";
    }

    private static string GetInput(GenerationTask task, string? configuredKey, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(configuredKey) && task.Inputs.TryGetValue(configuredKey, out var value))
            return value;
        return task.Inputs.GetValueOrDefault(fallback, "未命名Patch");
    }

    private static int? GetInt(GenerationTask task, string? key) =>
        !string.IsNullOrWhiteSpace(key) && task.Inputs.TryGetValue(key, out var value) && int.TryParse(value, out var result) ? result : null;
}
