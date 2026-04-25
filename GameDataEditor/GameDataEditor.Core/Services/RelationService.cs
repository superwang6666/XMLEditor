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
            RuleType.FixedValue => relation.Value ?? string.Empty,
            RuleType.Excel => ResolveInput(relation, inputs),
            RuleType.Formula => TokenSubstitutor.Apply(relation.Expression ?? string.Empty, inputs, target, rows),
            RuleType.Multiplier => Multiply(GetSourceValue(relation, rows), relation.Multiplier),
            RuleType.Concat => Concat(relation, rows, target, inputs),
            RuleType.AutoId => NextId(relation, tables, idGenerateService, template),
            _ => GetSourceValue(relation, rows)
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

    private static string ResolveInput(RelationRule relation, Dictionary<string, string> inputs)
    {
        var key = relation.Value ?? relation.Expression ?? relation.SourceField;
        return inputs.TryGetValue(key, out var value) ? value : string.Empty;
    }

    private static string Concat(RelationRule relation, Dictionary<string, List<XmlRow>> rows, XmlRow target, Dictionary<string, string> inputs)
    {
        var parts = relation.Parts.Count > 0
            ? relation.Parts
            : (relation.Expression ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        return string.Join(relation.Separator, parts.Select(p => ResolveToken(p, rows, target, inputs)));
    }

    private static string ResolveToken(string token, Dictionary<string, List<XmlRow>> rows, XmlRow target, Dictionary<string, string> inputs)
    {
        if (token.StartsWith("$", StringComparison.Ordinal))
            return target.Get(token[1..]);
        if (token.StartsWith("@", StringComparison.Ordinal))
            return inputs.GetValueOrDefault(token[1..], string.Empty);

        var dot = token.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0 && rows.TryGetValue(token[..dot], out var tableRows))
            return tableRows.FirstOrDefault()?.Get(token[(dot + 1)..]) ?? string.Empty;

        return token;
    }

    private static string Multiply(string raw, decimal multiplier) =>
        decimal.TryParse(raw, out var number) ? (number * multiplier).ToString("0.####") : string.Empty;
}
