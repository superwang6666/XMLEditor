using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class RelationService
{
    public void Apply(TaskTemplate template, Dictionary<string, List<XmlRow>> generatedByTable, Dictionary<string, string>? inputs = null)
    {
        foreach (var relation in template.Relations)
        {
            if (!generatedByTable.TryGetValue(relation.TargetTable, out var targets))
                continue;
            if (IsLocked(template, relation.TargetTable, relation.TargetField))
                continue;

            foreach (var target in targets)
            {
                var value = ResolveValue(relation, generatedByTable, target, inputs ?? new Dictionary<string, string>());
                if (value is not null && !string.IsNullOrWhiteSpace(relation.TargetField))
                    target.Set(relation.TargetField, value);
            }
        }
    }

    private static string? ResolveValue(RelationRule relation, Dictionary<string, List<XmlRow>> rows, XmlRow target, Dictionary<string, string> inputs)
    {
        return relation.RuleType switch
        {
            "FixedValue" => relation.Value ?? string.Empty,
            "Excel" => ResolveInput(relation, inputs),
            "Formula" => ApplyTokens(relation.Expression ?? string.Empty, rows, target, inputs),
            "Multiplier" => Multiply(GetSourceValue(relation, rows), relation.Multiplier),
            "Concat" => Concat(relation, rows, target, inputs),
            _ => GetSourceValue(relation, rows)
        };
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

    private static string ApplyTokens(string expression, Dictionary<string, List<XmlRow>> rows, XmlRow target, Dictionary<string, string> inputs)
    {
        var result = expression;
        foreach (var (key, value) in inputs)
            result = result.Replace($"{{{key}}}", value, StringComparison.OrdinalIgnoreCase);
        foreach (var (key, value) in target.Fields)
            result = result.Replace($"{{{key}}}", value, StringComparison.Ordinal);
        foreach (var (tableKey, tableRows) in rows)
        {
            var first = tableRows.FirstOrDefault();
            if (first is null)
                continue;
            foreach (var (field, value) in first.Fields)
                result = result.Replace($"{{{tableKey}.{field}}}", value, StringComparison.Ordinal);
        }

        return result;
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

    private static bool IsLocked(TaskTemplate template, string tableKey, string fieldName) =>
        template.LockedFields.TryGetValue(tableKey, out var fields)
        && fields.Contains(fieldName, StringComparer.Ordinal);
}
