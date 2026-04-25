using GameDataEditor.Core.Models;
using System.Text;

namespace GameDataEditor.Core.Services;

public class PatchService
{
    private readonly SingleLineXmlParser _parser = new();

    public PatchFragment BuildPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation)
    {
        var patchName = PatchNameResolver.Resolve(task, operation);
        var rows = LocatePatchRows(table, task, operation, patchName);

        if (rows.Count == 0)
            throw new InvalidOperationException($"找不到 Patch 标签区块：{patchName}（表 {table.TableKey}）。");

        foreach (var row in rows)
            ApplyPatchMappings(task, operation.TableKey, row);

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            SourceStartLine = rows.Min(r => r.SourceLineNumber),
            SourceEndLine = rows.Max(r => r.SourceLineNumber),
            Rows = rows
        };
    }

    public PatchFragment BuildAppendPatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation, IEnumerable<XmlRow> rowsToAppend)
    {
        var patchName = PatchNameResolver.Resolve(task, operation);
        if (!HasPatchBlock(table.FilePath, patchName))
            throw new InvalidOperationException($"找不到 Patch 标签区块：{patchName}（表 {table.TableKey}）。");

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            Rows = rowsToAppend.ToList()
        };
    }

    public PatchFragment BuildDeletePatchFragment(XmlTable table, GenerationTask task, TableOperationRule operation)
    {
        if (task.Template?.PatchOptions?.AllowDeleteRows != true)
            throw new InvalidOperationException($"模板不允许删除 Patch 行：{table.TableKey}");

        var patchName = PatchNameResolver.Resolve(task, operation);
        var rows = LocatePatchRows(table, task, operation, patchName);
        if (rows.Count == 0)
            throw new InvalidOperationException($"找不到 Patch 标签区块：{patchName}（表 {table.TableKey}）");

        return new PatchFragment
        {
            TableKey = table.TableKey,
            PatchName = patchName,
            SourceStartLine = rows.Min(r => r.SourceLineNumber),
            SourceEndLine = rows.Max(r => r.SourceLineNumber),
            IsDelete = true
        };
    }

    public List<XmlRow> LocateRows(string filePath, string patchName)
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

    public List<XmlRow> LocateByLineRange(string filePath, int startLine, int endLine)
    {
        var rows = new List<XmlRow>();
        var lineNumber = 0;

        foreach (var line in File.ReadLines(filePath, Encoding.UTF8))
        {
            lineNumber++;
            if (lineNumber < startLine)
                continue;
            if (lineNumber > endLine)
                break;

            if (_parser.TryParse(line, out var row))
            {
                row.SourceLineNumber = lineNumber;
                row.SourceTableKey = Path.GetFileNameWithoutExtension(filePath);
                rows.Add(row);
            }
        }

        return rows;
    }

    private List<XmlRow> LocatePatchRows(XmlTable table, GenerationTask task, TableOperationRule operation, string patchName)
    {
        var rows = LocateRows(table.FilePath, patchName);
        if (rows.Count == 0 && task.Template?.PatchOptions?.FallbackToLineRange == true)
        {
            var start = ResolveLineInput(task, operation.StartLineInputKey, "startLine");
            var end = ResolveLineInput(task, operation.EndLineInputKey, "endLine");
            if (start.HasValue && end.HasValue)
                rows = LocateByLineRange(table.FilePath, start.Value, end.Value);
        }

        return rows;
    }

    private static int? ResolveLineInput(GenerationTask task, string? configuredKey, string fallbackKey)
    {
        var raw = PatchNameResolver.GetInput(task, configuredKey, fallbackKey);
        return int.TryParse(raw, out var value) ? value : null;
    }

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

    private static void ApplyPatchMappings(GenerationTask task, string tableKey, XmlRow row)
    {
        foreach (var mapping in task.Template?.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)) ?? Enumerable.Empty<ExcelMapping>())
        {
            if (task.Template!.IsFieldLocked(tableKey, mapping.TargetField))
                continue;

            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            if (task.Inputs.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
                row.Set(mapping.TargetField, value);
        }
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
}
