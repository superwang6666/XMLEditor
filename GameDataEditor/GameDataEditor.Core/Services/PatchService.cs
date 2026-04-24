using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class PatchService
{
    private readonly SingleLineXmlParser _parser = new();

    public PatchFragment BuildPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation)
    {
        var patchName = BuildPatchName(task, operation);
        var startLine = GetInt(task, operation.StartLineInputKey);
        var endLine = GetInt(task, operation.EndLineInputKey);
        var rows = LocateRows(table.FilePath, patchName, startLine, endLine);

        foreach (var row in rows)
            ApplyPatchMappings(task, operation.TableKey, row);

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            StartLine = startLine,
            EndLine = endLine,
            Rows = rows
        };
    }

    public List<XmlRow> LocateRows(string filePath, string patchName, int? startLine, int? endLine)
    {
        var markerRows = LocateRowsByMarker(filePath, patchName);
        if (markerRows.Count > 0)
            return markerRows;

        if (startLine.HasValue && endLine.HasValue && startLine.Value > 0 && endLine.Value >= startLine.Value)
            return LocateRowsByLineRange(filePath, startLine.Value, endLine.Value);

        return new();
    }

    public bool HasBalancedPatchMarkers(string filePath, out string error)
    {
        var stack = new Stack<string>();
        var lineNumber = 0;
        foreach (var line in File.ReadLines(filePath))
        {
            lineNumber++;
            var begin = ExtractMarkerName(line, "BEGIN_PATCH");
            if (begin is not null)
            {
                stack.Push(begin);
                continue;
            }

            var end = ExtractMarkerName(line, "END_PATCH");
            if (end is null)
                continue;

            if (stack.Count == 0 || stack.Pop() != end)
            {
                error = $"Patch 标签不成对：第 {lineNumber} 行 {line.Trim()}";
                return false;
            }
        }

        if (stack.Count > 0)
        {
            error = $"Patch 标签缺少 END_PATCH：{stack.Peek()}";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private List<XmlRow> LocateRowsByMarker(string filePath, string patchName)
    {
        var rows = new List<XmlRow>();
        var inside = false;
        var lineNumber = 0;

        foreach (var line in File.ReadLines(filePath))
        {
            lineNumber++;
            if (!inside && line.Contains($"BEGIN_PATCH {patchName}", StringComparison.Ordinal))
            {
                inside = true;
                continue;
            }

            if (inside && line.Contains($"END_PATCH {patchName}", StringComparison.Ordinal))
                break;

            if (inside && _parser.TryParse(line, out var row))
            {
                row.SourceLineNumber = lineNumber;
                rows.Add(row);
            }
        }

        return rows;
    }

    private List<XmlRow> LocateRowsByLineRange(string filePath, int startLine, int endLine)
    {
        var rows = new List<XmlRow>();
        var lineNumber = 0;

        foreach (var line in File.ReadLines(filePath))
        {
            lineNumber++;
            if (lineNumber < startLine)
                continue;
            if (lineNumber > endLine)
                break;

            if (_parser.TryParse(line, out var row))
            {
                row.SourceLineNumber = lineNumber;
                rows.Add(row);
            }
        }

        return rows;
    }

    private static void ApplyPatchMappings(GenerationTask task, string tableKey, XmlRow row)
    {
        foreach (var mapping in task.Template?.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)) ?? Enumerable.Empty<ExcelMapping>())
        {
            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            if (task.Inputs.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
                row.Set(mapping.TargetField, value);
        }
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

    private static string? ExtractMarkerName(string line, string marker)
    {
        var start = line.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return null;

        var nameStart = start + marker.Length;
        var end = line.IndexOf("-->", nameStart, StringComparison.Ordinal);
        return end < 0 ? line[nameStart..].Trim() : line[nameStart..end].Trim();
    }
}
