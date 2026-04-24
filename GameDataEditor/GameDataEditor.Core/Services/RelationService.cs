using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class RelationService
{
    public void Apply(TaskTemplate template, Dictionary<string, List<XmlRow>> generatedByTable)
    {
        foreach (var relation in template.Relations)
        {
            if (!generatedByTable.TryGetValue(relation.TargetTable, out var targets))
                continue;

            foreach (var target in targets)
            {
                var value = ResolveValue(relation, generatedByTable, target);
                if (value is not null && !string.IsNullOrWhiteSpace(relation.TargetField))
                    target.Set(relation.TargetField, value);
            }
        }
    }

    private static string? ResolveValue(RelationRule relation, Dictionary<string, List<XmlRow>> rows, XmlRow target)
    {
        return relation.RuleType switch
        {
            "FixedValue" => relation.Value ?? string.Empty,
            "Multiplier" => Multiply(GetSourceValue(relation, rows), relation.Multiplier),
            "Concat" => string.Join(relation.Separator, relation.Parts.Select(p => p.StartsWith("$", StringComparison.Ordinal) ? target.Get(p[1..]) : p)),
            _ => GetSourceValue(relation, rows)
        };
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
