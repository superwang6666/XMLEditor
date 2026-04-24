using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class ValidationService
{
    private readonly PropertyParserService _propertyParser = new();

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

        if (task.Inputs.TryGetValue("property", out var property) && !_propertyParser.IsValid(property, out var error))
            messages.Add(Error($"Property 格式错误：{error}", task.TaskId, fieldName: "property"));

        return messages;
    }

    public List<ValidationMessage> ValidateGeneratedRows(GenerationTask task, IEnumerable<XmlRow> rows, Dictionary<string, XmlTable> tables)
    {
        var messages = new List<ValidationMessage>();
        foreach (var row in rows)
        {
            if (!tables.TryGetValue(row.SourceTableKey, out var table))
                continue;

            foreach (var (field, index) in table.UniqueIndexes)
            {
                var value = row.Get(field);
                if (!string.IsNullOrWhiteSpace(value) && index.Contains(value))
                    messages.Add(Error($"字段 {field} 重复：{value}", task.TaskId, table.TableKey, field));
            }
        }

        return messages;
    }

    private static ValidationMessage Error(string message, string? taskId = null, string? tableKey = null, string? fieldName = null) =>
        new() { Level = "Error", Message = message, TaskId = taskId, TableKey = tableKey, FieldName = fieldName };
}
