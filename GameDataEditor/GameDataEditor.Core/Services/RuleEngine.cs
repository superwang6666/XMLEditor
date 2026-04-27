using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class RuleEngine
{
    private readonly RelationService _relationService;

    public RuleEngine(RelationService? relationService = null)
    {
        _relationService = relationService ?? new RelationService();
    }

    public List<XmlRow> PreviewAddRows(GenerationTask task, Dictionary<string, XmlTable> tables, ConstantsConfig? constants = null)
    {
        if (task.Template is null)
            throw new InvalidOperationException("任务没有模板。");

        var idGenerateService = new IdGenerateService();
        var generatedByTable = new Dictionary<string, List<XmlRow>>(StringComparer.Ordinal);

        foreach (var op in task.Template.Operations.Where(o => o.OperationType is OperationType.Add or OperationType.AppendInPatch))
        {
            if (!tables.TryGetValue(op.TableKey, out var table))
                throw new InvalidOperationException($"未加载表：{op.TableKey}");

            var loopTable = op.LoopTableKey is not null && constants?.LoopTables.TryGetValue(op.LoopTableKey, out var lt) == true ? lt : null;
            var count = ResolveRowCount(op, task.Inputs, loopTable);
            for (var index = 0; index < count; index++)
            {
                var row = new XmlRow
                {
                    NodeName = string.IsNullOrWhiteSpace(op.RowNodeName) ? table.RowNodeName : op.RowNodeName,
                    SourceTableKey = op.TableKey,
                    IsNew = true
                };

                ApplyDefaults(task.Template, op.TableKey, row);
                ApplyExcelMappings(task.Template, task.Inputs, op.TableKey, row, constants);
                ApplyLoop(op, task.Inputs, index, row);
                if (loopTable is not null)
                    ApplyLoopTable(loopTable, index, row);
                ApplyIdRules(task.Template, op, table, row, idGenerateService);
                EnsureHeaders(table, row);

                if (!generatedByTable.TryGetValue(op.TableKey, out var rows))
                    generatedByTable[op.TableKey] = rows = new List<XmlRow>();
                rows.Add(row);
            }
        }

        _relationService.Apply(task.Template, generatedByTable, tables, idGenerateService, task.Inputs);
        return generatedByTable.Values.SelectMany(r => r).ToList();
    }

    private static int ResolveRowCount(TableOperationRule op, Dictionary<string, string> inputs, LoopTableConfig? loopTable)
    {
        if (loopTable is not null)
            return loopTable.Rows.Count;

        var start = ResolveInt(op.LoopStart, op.LoopStartInputKey, inputs, WellKnownInputKeys.RewardStart);
        var end = ResolveInt(op.LoopEnd, op.LoopEndInputKey, inputs, WellKnownInputKeys.RewardEnd);
        if (start.HasValue && end.HasValue)
            return Math.Abs(end.Value - start.Value) + 1;

        return Math.Max(0, op.RowCount);
    }

    private static void ApplyDefaults(TaskTemplate template, string tableKey, XmlRow row)
    {
        foreach (var r in template.FieldDefaults.Where(r =>
            string.Equals(r.TableKey, tableKey, StringComparison.Ordinal) &&
            !string.IsNullOrEmpty(r.Value)))
            row.Set(r.FieldName, r.Value);
    }

    private static void ApplyExcelMappings(TaskTemplate template, Dictionary<string, string> inputs, string tableKey, XmlRow row, ConstantsConfig? constants)
    {
        foreach (var mapping in template.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)))
        {
            if (template.IsFieldLocked(tableKey, mapping.TargetField))
                continue;

            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            var inputValue = inputs.TryGetValue(key, out var v) ? v
                           : inputs.TryGetValue(mapping.ExcelColumn, out v) ? v
                           : null;

            if (mapping.FieldEnumName is not null && constants?.FieldEnums.TryGetValue(mapping.FieldEnumName, out var enumConfig) == true)
            {
                var label = inputValue ?? string.Empty;
                var option = enumConfig.Options.FirstOrDefault(o => string.Equals(o.Label, label, StringComparison.Ordinal));
                if (option?.Values.TryGetValue(mapping.TargetField, out var enumVal) == true)
                    row.Set(mapping.TargetField, enumVal);
                else if (!string.IsNullOrEmpty(mapping.DefaultValue))
                    row.Set(mapping.TargetField, mapping.DefaultValue);
            }
            else if (mapping.TierTableKey is not null && constants?.TierTables.TryGetValue(mapping.TierTableKey, out var tierConfig) == true)
            {
                var tier = inputValue ?? string.Empty;
                var tierRow = tierConfig.Rows.FirstOrDefault(r => string.Equals(r.Tier, tier, StringComparison.Ordinal));
                if (tierRow?.Values.TryGetValue(mapping.TargetField, out var tierVal) == true)
                    row.Set(mapping.TargetField, tierVal);
                else if (!string.IsNullOrEmpty(mapping.DefaultValue))
                    row.Set(mapping.TargetField, mapping.DefaultValue);
            }
            else if (inputValue is not null)
            {
                row.Set(mapping.TargetField, inputValue);
            }
            else if (!string.IsNullOrEmpty(mapping.DefaultValue))
            {
                row.Set(mapping.TargetField, mapping.DefaultValue);
            }
        }
    }

    private static void ApplyLoopTable(LoopTableConfig loopTable, int index, XmlRow row)
    {
        if (index >= loopTable.Rows.Count)
            return;

        var loopRow = loopTable.Rows[index];
        row.Set(loopTable.KeyField, loopRow.Key);
        foreach (var (field, val) in loopRow.Values)
            row.Set(field, val);
    }

    private static void ApplyLoop(TableOperationRule op, Dictionary<string, string> inputs, int index, XmlRow row)
    {
        if (string.IsNullOrWhiteSpace(op.LoopField))
            return;

        var start = ResolveInt(op.LoopStart, op.LoopStartInputKey, inputs, WellKnownInputKeys.RewardStart);
        var end = ResolveInt(op.LoopEnd, op.LoopEndInputKey, inputs, WellKnownInputKeys.RewardEnd);
        if (!start.HasValue)
            return;

        var value = start.Value <= end.GetValueOrDefault(start.Value)
            ? start.Value + index
            : start.Value - index;
        row.Set(op.LoopField, value.ToString());
    }

    private void ApplyIdRules(TaskTemplate template, TableOperationRule op, XmlTable table, XmlRow row, IdGenerateService idGenerateService)
    {
        var idRule = template.IdRules.FirstOrDefault(r => r.TableKey == op.TableKey && r.FieldName == op.IdField)
            ?? new IdRule { TableKey = op.TableKey, FieldName = op.IdField, Step = 1 };
        row.Set(idRule.FieldName, idGenerateService.Next(table, idRule.FieldName, idRule.Step, idRule.StartValue > 0 ? idRule.StartValue : null).ToString());
    }

    private static int? ResolveInt(int? configuredValue, string? configuredInputKey, Dictionary<string, string> inputs, string fallbackKey)
    {
        if (configuredValue.HasValue)
            return configuredValue.Value;

        if (!string.IsNullOrWhiteSpace(configuredInputKey)
            && inputs.TryGetValue(configuredInputKey, out var configuredRaw)
            && int.TryParse(configuredRaw, out var configuredResult))
            return configuredResult;

        if (inputs.TryGetValue(fallbackKey, out var raw) && int.TryParse(raw, out var result))
            return result;

        return null;
    }

    private static void EnsureHeaders(XmlTable table, XmlRow row)
    {
        foreach (var field in row.Fields.Keys)
        {
            if (!table.Headers.Contains(field, StringComparer.Ordinal))
                table.Headers.Add(field);
        }
    }
}
