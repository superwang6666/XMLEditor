using GameDataEditor.Core.Models;
using System.Text;

namespace GameDataEditor.Core.Services;

public class PatchService
{
    private readonly SingleLineXmlParser _parser = new();

    public PatchFragment BuildPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation)
    {
        var patchName = BuildPatchName(task, operation);
        var rows = LocateRows(table.FilePath, patchName);
        if (rows.Count == 0)
            throw new InvalidOperationException($"找不到 Patch 标签区块：{patchName}（表 {table.TableKey}）。");

        foreach (var row in rows)
            ApplyPatchMappings(task, operation.TableKey, row);

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            Rows = rows
        };
    }

    public PatchFragment BuildAppendPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation, IEnumerable<XmlRow> rowsToAppend)
    {
        var patchName = BuildPatchName(task, operation);
        if (!HasPatchBlock(table.FilePath, patchName))
            throw new InvalidOperationException($"找不到 Patch 标签区块：{patchName}（表 {table.TableKey}）。");

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            Rows = rowsToAppend.ToList()
        };
    }

    public List<XmlRow> LocateRows(string filePath, string patchName) => LocateRowsByMarker(filePath, patchName);

    public bool HasPatchBlock(string filePath, string patchName)
    {
        var hasBegin = false;
        foreach (var line in File.ReadLines(filePath, Encoding.UTF8))
        {
            if (!hasBegin && line.Contains($"BEGIN_PATCH {patchName}", StringComparison.Ordinal))
            {
                hasBegin = true;
                continue;
            }

            if (hasBegin && line.Contains($"END_PATCH {patchName}", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public bool HasBalancedPatchMarkers(string filePath, out string error)
    {
        var stack = new Stack<string>();
        var lineNumber = 0;
        foreach (var line in File.ReadLines(filePath, Encoding.UTF8))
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

        foreach (var line in File.ReadLines(filePath, Encoding.UTF8))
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

    private static void ApplyPatchMappings(GenerationTask task, string tableKey, XmlRow row)
    {
        foreach (var mapping in task.Template?.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)) ?? Enumerable.Empty<ExcelMapping>())
        {
            if (IsLocked(task.Template, tableKey, mapping.TargetField))
                continue;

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

    private static string? ExtractMarkerName(string line, string marker)
    {
        var start = line.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return null;

        var nameStart = start + marker.Length;
        var end = line.IndexOf("-->", nameStart, StringComparison.Ordinal);
        return end < 0 ? line[nameStart..].Trim() : line[nameStart..end].Trim();
    }

    private static bool IsLocked(TaskTemplate? template, string tableKey, string fieldName) =>
        template?.LockedFields.TryGetValue(tableKey, out var fields) == true
        && fields.Contains(fieldName, StringComparer.Ordinal);
}
