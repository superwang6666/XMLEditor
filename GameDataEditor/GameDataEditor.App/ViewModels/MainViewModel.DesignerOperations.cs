using System.Collections.ObjectModel;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel
{
    private void UpsertTableDisplay(XmlTable table)
    {
        var existing = XmlFiles.FirstOrDefault(f => f.TableKey == table.TableKey);
        var display = new XmlTableDisplay
        {
            TableKey = table.TableKey,
            FileName = table.FileName,
            RowNodeName = table.RowNodeName,
            RowCount = table.RowCount,
            Headers = string.Join(", ", table.Headers),
            MaxIds = string.Join(", ", table.MaxIdsByField.Select(p => $"{p.Key}:{p.Value}"))
        };

        if (existing is not null)
            XmlFiles.Remove(existing);
        XmlFiles.Add(display);
    }

    private void RefreshAvailableTables()
    {
        AvailableTables.Clear();
        foreach (var tableKey in _tables.Keys.OrderBy(k => k))
            AvailableTables.Add(tableKey);
    }

    public IReadOnlyList<string> GetTableKeys() =>
        _tables.Keys.OrderBy(k => k).ToList();

    public IReadOnlyList<string> GetHeadersForTable(string tableKey)
    {
        if (string.IsNullOrWhiteSpace(tableKey) || !_tables.TryGetValue(tableKey, out var table))
            return Array.Empty<string>();

        return table.Headers.Where(h => !string.IsNullOrWhiteSpace(h)).ToList();
    }

    public string GetRowNodeNameForTable(string tableKey) =>
        _tables.TryGetValue(tableKey, out var table) ? table.RowNodeName : string.Empty;

    public void AddExcelMappingFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerExcelMappings, fields,
            field => new ExcelMapping { ExcelColumn = field, InputKey = field, TargetTable = tableKey, TargetField = field },
            (v, field) => string.Equals(v.TargetTable, tableKey, StringComparison.Ordinal) && string.Equals(v.TargetField, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"Excel 映射没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加 Excel 映射：{tableKey} +{added} 个字段。");
    }

    public void AddIdRuleFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerIdRules, fields,
            field => new IdRule { TableKey = tableKey, FieldName = field, Mode = "AutoIncrement", Step = 1 },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"ID 规则没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加 ID 规则：{tableKey} +{added} 个字段。");
    }

    public void AddOperationFromFields(string tableKey, IEnumerable<string> idFields, IEnumerable<string> loopFields, string operationType, string? patchNameInputKey)
    {
        if (string.IsNullOrWhiteSpace(tableKey))
        {
            Log("添加操作失败：没有选择表。");
            return;
        }

        var ids = idFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0)
        {
            Log("添加操作失败：没有选择 ID 字段。");
            return;
        }

        var loops = loopFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal).ToList();
        foreach (var idField in ids)
        {
            var loopField = loops.Count == 0 ? null : loops[Math.Min(ids.IndexOf(idField), loops.Count - 1)];
            var resolvedOpType = string.IsNullOrWhiteSpace(operationType)
                ? (CurrentMode == TemplateMode.Modify ? OperationType.Modify : OperationType.Add)
                : (Enum.TryParse<OperationType>(operationType, out var opType) ? opType : OperationType.Add);
            DesignerOperations.Add(new TableOperationRule
            {
                OperationId = $"op_{DesignerOperations.Count + 1}",
                OperationType = resolvedOpType,
                TableKey = tableKey,
                RowNodeName = GetRowNodeNameForTable(tableKey),
                IdField = idField,
                LoopField = loopField,
                LoopStartInputKey = WellKnownInputKeys.RewardStart,
                LoopEndInputKey = WellKnownInputKeys.RewardEnd,
                PatchNameInputKey = string.IsNullOrWhiteSpace(patchNameInputKey) ? null : patchNameInputKey
            });
        }

        Log($"已添加多表操作：{tableKey} +{ids.Count} 个 ID 字段。");
    }

    public void AddRelations(string sourceTable, string sourceField, string targetTable, IEnumerable<string> targetFields, string ruleType, string expression, decimal multiplier)
    {
        var added = 0;
        var rt = string.IsNullOrWhiteSpace(ruleType) || !Enum.TryParse<RuleType>(ruleType, out var parsed) ? RuleType.Formula : parsed;
        foreach (var targetField in targetFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal))
        {
            if (DesignerRelations.Any(v =>
                    string.Equals(v.SourceTable, sourceTable, StringComparison.Ordinal) &&
                    string.Equals(v.SourceField, sourceField, StringComparison.Ordinal) &&
                    string.Equals(v.TargetTable, targetTable, StringComparison.Ordinal) &&
                    string.Equals(v.TargetField, targetField, StringComparison.Ordinal)))
                continue;

            DesignerRelations.Add(new RelationRule
            {
                SourceTable = sourceTable,
                SourceField = sourceField,
                TargetTable = targetTable,
                TargetField = targetField,
                RuleType = rt,
                Expression = !string.IsNullOrWhiteSpace(expression) ? expression : $"{{{sourceTable}.{sourceField}}}",
                Multiplier = multiplier
            });
            added++;
        }

        Log(added == 0
            ? "关系规则没有新增：选择的源字段和目标字段关系已存在。"
            : $"已添加关系规则：{sourceTable}.{sourceField} -> {targetTable} +{added} 个字段。");
    }

    public void AddFieldDefaultFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerFieldDefaults, fields,
            field => new FieldDefaultRule { TableKey = tableKey, FieldName = field, Value = GetManualInputReferenceValue(tableKey, field), IsLocked = true },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"默认/锁定字段没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加默认/锁定字段：{tableKey} +{added} 个。");
    }

    private static int AddDistinctFields<T>(
        ObservableCollection<T> collection,
        IEnumerable<string> fields,
        Func<string, T> factory,
        Func<T, string, bool> isDuplicate)
    {
        var added = 0;
        foreach (var field in fields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal))
        {
            if (collection.Any(v => isDuplicate(v, field)))
                continue;
            collection.Add(factory(field));
            added++;
        }
        return added;
    }
}
