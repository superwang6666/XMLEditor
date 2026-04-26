using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class ValidationService
{
    private readonly PropertyParserService _propertyParser = new();
    private readonly PatchService _patchService = new();

    public List<ValidationMessage> ValidateTask(GenerationTask task, Dictionary<string, XmlTable> tables)
    {
        var messages = new List<ValidationMessage>();
        if (task.Template is null)
        {
            messages.Add(Error("任务没有模板。", task.TaskId));
            return messages;
        }

        foreach (var tableKey in task.Template.RequiredTables)
        {
            if (!tables.ContainsKey(tableKey))
                messages.Add(Error($"缺少 XML 表：{tableKey}", task.TaskId, tableKey));
        }

        foreach (var mapping in task.Template.ExcelMappings.Where(m => m.Required))
        {
            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            if (!task.Inputs.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                messages.Add(Error($"缺少必填 Excel 字段：{key}", task.TaskId, mapping.TargetTable, mapping.TargetField));
        }

        foreach (var (tableKey, fields) in task.Template.RequiredFields)
        {
            foreach (var field in fields)
            {
                var hasSource = task.Template.ExcelMappings.Any(m => m.TargetTable == tableKey && m.TargetField == field)
                    || task.Template.FieldDefaults.Any(r => string.Equals(r.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(r.FieldName, field, StringComparison.Ordinal) && !string.IsNullOrEmpty(r.Value))
                    || task.Template.IdRules.Any(r => r.TableKey == tableKey && r.FieldName == field)
                    || task.Template.Relations.Any(r => r.TargetTable == tableKey && r.TargetField == field)
                    || task.Template.FormulaRules.Any(r => r.TargetTable == tableKey && r.TargetField == field);

                if (!hasSource)
                    messages.Add(Warning($"必填字段 {tableKey}.{field} 没有可见来源。", task.TaskId, tableKey, field));
            }
        }

        foreach (var propertyInput in task.Inputs.Where(i => i.Key.Contains("property", StringComparison.OrdinalIgnoreCase)))
        {
            if (!_propertyParser.IsValid(propertyInput.Value, out var error))
                messages.Add(Error($"Property 格式错误：{error}", task.TaskId, fieldName: propertyInput.Key));
        }

        foreach (var op in task.Template.Operations.Where(o => o.OperationType is OperationType.Modify or OperationType.AppendInPatch or OperationType.Delete))
        {
            if (!tables.TryGetValue(op.TableKey, out var table))
                continue;

            if (op.OperationType == OperationType.Delete && task.Template.PatchOptions?.AllowDeleteRows != true)
            {
                messages.Add(Error("模板未允许删除 Patch 行。", task.TaskId, op.TableKey));
                continue;
            }

            if (!_patchService.HasBalancedPatchMarkers(table.FilePath, out var error))
                messages.Add(Error(error, task.TaskId, op.TableKey));

            var hasMarkerInputs = HasInput(task, op.PatchNameInputKey) || HasInput(task, "patchName");
            if (!hasMarkerInputs)
            {
                messages.Add(Error("Patch 修改必须提供 patchName 或操作规则中的 PatchNameInputKey。", task.TaskId, op.TableKey));
                continue;
            }

            var patchName = PatchNameResolver.Resolve(task, op);
            if (!_patchService.HasPatchBlock(table.FilePath, patchName) && task.Template.PatchOptions?.FallbackToLineRange == true)
            {
                var hasStart = HasInput(task, op.StartLineInputKey) || HasInput(task, "startLine");
                var hasEnd = HasInput(task, op.EndLineInputKey) || HasInput(task, "endLine");
                if (!hasStart || !hasEnd)
                    messages.Add(Error($"找不到 Patch 标签区块：{patchName}，且缺少行号兜底 startLine/endLine。", task.TaskId, op.TableKey));
                continue;
            }

            if (!_patchService.HasPatchBlock(table.FilePath, patchName))
                messages.Add(Error($"找不到 Patch 标签区块：{patchName}", task.TaskId, op.TableKey));
        }

        return messages;
    }

    public List<ValidationMessage> ValidateGeneratedRows(GenerationTask task, IEnumerable<XmlRow> rows, Dictionary<string, XmlTable> tables)
    {
        var messages = new List<ValidationMessage>();
        var generatedUnique = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (!tables.TryGetValue(row.SourceTableKey, out var table))
                continue;

            foreach (var (field, index) in table.UniqueIndexes)
            {
                var value = row.Get(field);
                if (string.IsNullOrWhiteSpace(value))
                    continue;

                if (index.Contains(value))
                    messages.Add(Error($"字段 {field} 重复：{value}", task.TaskId, table.TableKey, field));

                var uniqueKey = $"{table.TableKey}.{field}";
                if (!generatedUnique.TryGetValue(uniqueKey, out var set))
                    generatedUnique[uniqueKey] = set = new HashSet<string>(StringComparer.Ordinal);
                if (!set.Add(value))
                    messages.Add(Error($"本次生成字段 {field} 重复：{value}", task.TaskId, table.TableKey, field));
            }
        }

        return messages;
    }

    private static bool HasInput(GenerationTask task, string? key) =>
        !string.IsNullOrWhiteSpace(key) && task.Inputs.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value);

    private static ValidationMessage Error(string message, string? taskId = null, string? tableKey = null, string? fieldName = null) =>
        new() { Level = "Error", Message = message, TaskId = taskId, TableKey = tableKey, FieldName = fieldName };

    private static ValidationMessage Warning(string message, string? taskId = null, string? tableKey = null, string? fieldName = null) =>
        new() { Level = "Warning", Message = message, TaskId = taskId, TableKey = tableKey, FieldName = fieldName };
}
