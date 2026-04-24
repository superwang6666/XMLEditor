using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class RuleEngine
{
    private readonly IdGenerateService _idGenerateService;
    private readonly RelationService _relationService;

    public RuleEngine(IdGenerateService? idGenerateService = null, RelationService? relationService = null)
    {
        _idGenerateService = idGenerateService ?? new IdGenerateService();
        _relationService = relationService ?? new RelationService();
    }

    public List<XmlRow> PreviewAddRows(GenerationTask task, Dictionary<string, XmlTable> tables)
    {
        if (task.Template is null)
            throw new InvalidOperationException("任务没有模板。");

        var generatedByTable = new Dictionary<string, List<XmlRow>>(StringComparer.Ordinal);

        foreach (var op in task.Template.Operations.Where(o => o.OperationType is "Add" or "AppendInPatch"))
        {
            if (!tables.TryGetValue(op.TableKey, out var table))
                throw new InvalidOperationException($"未加载表：{op.TableKey}");

            var count = ResolveRowCount(op);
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
                ApplyLoop(op, index, row);
                ApplyIdRules(task.Template, op, table, row);
                ApplyFormulaRules(task.Template, task.Inputs, row, op.TableKey, generatedByTable);
                EnsureHeaders(table, row);

                if (!generatedByTable.TryGetValue(op.TableKey, out var rows))
                    generatedByTable[op.TableKey] = rows = new List<XmlRow>();
                rows.Add(row);
            }
        }

        _relationService.Apply(task.Template, generatedByTable, task.Inputs);
        return generatedByTable.Values.SelectMany(r => r).ToList();
    }

    private static int ResolveRowCount(TableOperationRule op)
    {
        if (op.LoopStart.HasValue && op.LoopEnd.HasValue)
            return Math.Abs(op.LoopEnd.Value - op.LoopStart.Value) + 1;
        return Math.Max(0, op.RowCount);
    }

    private static void ApplyDefaults(TaskTemplate template, string tableKey, XmlRow row)
    {
        if (!template.DefaultValues.TryGetValue(tableKey, out var defaults))
            return;

        foreach (var (field, value) in defaults)
            row.Set(field, value);
    }

    private static void ApplyExcelMappings(TaskTemplate template, Dictionary<string, string> inputs, string tableKey, XmlRow row)
    {
        foreach (var mapping in template.ExcelMappings.Where(m => m.TargetTable == tableKey && !string.IsNullOrWhiteSpace(m.TargetField)))
        {
            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            if (inputs.TryGetValue(key, out var value) || inputs.TryGetValue(mapping.ExcelColumn, out value))
                row.Set(mapping.TargetField, value);
        }
    }

    private static void ApplyLoop(TableOperationRule op, int index, XmlRow row)
    {
        if (string.IsNullOrWhiteSpace(op.LoopField) || !op.LoopStart.HasValue)
            return;

        var value = op.LoopStart.Value <= op.LoopEnd.GetValueOrDefault(op.LoopStart.Value)
            ? op.LoopStart.Value + index
            : op.LoopStart.Value - index;
        row.Set(op.LoopField, value.ToString());
    }

    private void ApplyIdRules(TaskTemplate template, TableOperationRule op, XmlTable table, XmlRow row)
    {
        var idRule = template.IdRules.FirstOrDefault(r => r.TableKey == op.TableKey && r.FieldName == op.IdField)
            ?? new IdRule { TableKey = op.TableKey, FieldName = op.IdField, Step = 1 };
        row.Set(idRule.FieldName, _idGenerateService.Next(table, idRule.FieldName, idRule.Step, idRule.StartValue > 0 ? idRule.StartValue : null).ToString());
    }

    private static void ApplyFormulaRules(TaskTemplate template, Dictionary<string, string> inputs, XmlRow row, string tableKey, Dictionary<string, List<XmlRow>> generatedByTable)
    {
        foreach (var formula in template.FormulaRules.Where(f => f.TargetTable == tableKey))
        {
            var value = formula.Expression;
            foreach (var (key, input) in inputs)
                value = value.Replace($"{{{key}}}", input, StringComparison.OrdinalIgnoreCase);
            foreach (var (key, input) in row.Fields)
                value = value.Replace($"{{{key}}}", input, StringComparison.Ordinal);
            foreach (var (sourceTable, rows) in generatedByTable)
            {
                var first = rows.FirstOrDefault();
                if (first is null)
                    continue;
                foreach (var (field, fieldValue) in first.Fields)
                    value = value.Replace($"{{{sourceTable}.{field}}}", fieldValue, StringComparison.Ordinal);
            }
            row.Set(formula.TargetField, value);
        }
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
