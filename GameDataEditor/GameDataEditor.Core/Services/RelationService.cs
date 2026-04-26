using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class RelationService
{
    public void Apply(
        TaskTemplate template,
        Dictionary<string, List<XmlRow>> generatedByTable,
        Dictionary<string, XmlTable> tables,
        IdGenerateService idGenerateService,
        Dictionary<string, string>? inputs = null)
    {
        foreach (var relation in template.Relations)
        {
            if (!generatedByTable.TryGetValue(relation.TargetTable, out var targets))
                continue;
            if (template.IsFieldLocked(relation.TargetTable, relation.TargetField))
                continue;

            foreach (var target in targets)
            {
                var value = ResolveValue(relation, generatedByTable, tables, target, idGenerateService, template, inputs ?? new Dictionary<string, string>());
                if (value is not null && !string.IsNullOrWhiteSpace(relation.TargetField))
                    target.Set(relation.TargetField, value);
            }
        }
    }

    private static string? ResolveValue(
        RelationRule relation,
        Dictionary<string, List<XmlRow>> rows,
        Dictionary<string, XmlTable> tables,
        XmlRow target,
        IdGenerateService idGenerateService,
        TaskTemplate template,
        Dictionary<string, string> inputs)
    {
        return relation.RuleType switch
        {
            RuleType.Formula => TokenSubstitutor.Apply(relation.Expression, inputs, target, rows),
            RuleType.Multiplier => Multiply(GetSourceValue(relation, rows), relation.Multiplier),
            RuleType.AutoId => NextId(relation, tables, idGenerateService, template),
            _ => string.Empty
        };
    }

    private static string NextId(RelationRule relation, Dictionary<string, XmlTable> tables, IdGenerateService idGenerateService, TaskTemplate template)
    {
        if (!tables.TryGetValue(relation.TargetTable, out var table))
            return string.Empty;

        var field = !string.IsNullOrWhiteSpace(relation.TargetField)
            ? relation.TargetField
            : !string.IsNullOrWhiteSpace(relation.SourceField) ? relation.SourceField : "ID";
        var rule = template.IdRules.FirstOrDefault(r => r.TableKey == relation.TargetTable && r.FieldName == field);
        return idGenerateService.Next(table, field, rule?.Step ?? 1, rule is { StartValue: > 0 } ? rule.StartValue : null).ToString();
    }

    private static string GetSourceValue(RelationRule relation, Dictionary<string, List<XmlRow>> rows)
    {
        if (!rows.TryGetValue(relation.SourceTable, out var sourceRows))
            return string.Empty;
        return sourceRows.FirstOrDefault()?.Get(relation.SourceField) ?? string.Empty;
    }

    private static string Multiply(string raw, decimal multiplier) =>
        decimal.TryParse(raw, out var number) ? (number * multiplier).ToString("0.####") : string.Empty;
}
