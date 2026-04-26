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

    public List<XmlRow> PreviewAddRows(GenerationTask task, Dictionary<string, XmlTable> tables)
    {
        if (task.Template is null)
            throw new InvalidOperationException("任务没有模板。");

        var idGenerateService = new IdGenerateService();
        var generatedByTable = new Dictionary<string, List<XmlRow>>(StringComparer.Ordinal);

        foreach (var op in task.Template.Operations.Where(o => o.OperationType is OperationType.Add or OperationType.AppendInPatch))
        {
            if (!tables.TryGetValue(op.TableKey, out var table))
                throw new InvalidOperationException($"未加载表：{op.TableKey}");

            var count = ResolveRowCount(op, task.Inputs);
            for (var index = 0; index < count; index++)
            {
                var row = new XmlRow
                {
                    NodeName = string.IsNullOrWhiteSpace(op.RowNodeName) ? table.RowNodeName : op.RowNodeName,
                    SourceTableKey = op.TableKey,
                    IsNew = true
                };

                ApplyDefaults(task.Template, op.TableKey, row);
                ApplyExcelMappings(task.Template, task.Inputs, op.TableKey, row);
                ApplyLoop(op, task.Inputs, index, row);
                ApplyIdRules(task.Template, op, table, row, idGenerateService);
                EnsureHeaders(table, row);

                if (!generatedByTable.TryGetValue(op.TableKey, out var rows))
                    generatedByTable[op.TableKey] = rows = new List<XmlRow>();
                rows.Add(row);
            }
        }

        _relationService.Apply(task.Template, generatedByTable, tables, idGenerateService, task.Inputs);
        foreach (var row in generatedByTable.Values.SelectMany(r => r))
            ApplyFormulaRules(task.Template, task.Inputs, row, row.SourceTableKey, generatedByTable);
        return generatedByTable.Values.SelectMany(r => r).ToList();
    }

    private static int ResolveRowCount(TableOperationRule op, Dictionary<string, string> inputs)
    {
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

    private static void ApplyExcelMappings(TaskTemplate template, Dictionary<string, string> inputs, string tableKey, XmlRow row)
    {
        foreach (var mapping in template.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)))
        {
            if (template.IsFieldLocked(tableKey, mapping.TargetField))
                continue;

            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            if (inputs.TryGetValue(key, out var value) || inputs.TryGetValue(mapping.ExcelColumn, out value))
                row.Set(mapping.TargetField, value);
            else if (!string.IsNullOrEmpty(mapping.DefaultValue))
                row.Set(mapping.TargetField, mapping.DefaultValue);
        }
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

    private static void ApplyFormulaRules(TaskTemplate template, Dictionary<string, string> inputs, XmlRow row, string tableKey, Dictionary<string, List<XmlRow>> generatedByTable)
    {
        foreach (var formula in template.FormulaRules.Where(f => f.TargetTable == tableKey))
        {
            if (template.IsFieldLocked(tableKey, formula.TargetField))
                continue;

            var value = TokenSubstitutor.Apply(formula.Expression, inputs, row, generatedByTable);
            row.Set(formula.TargetField, value);
        }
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
