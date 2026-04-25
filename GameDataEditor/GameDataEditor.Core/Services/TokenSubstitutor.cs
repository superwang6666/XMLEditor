using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public static class TokenSubstitutor
{
    public static string Apply(
        string expression,
        Dictionary<string, string> inputs,
        XmlRow? currentRow,
        Dictionary<string, List<XmlRow>>? generatedByTable)
    {
        var result = expression;

        foreach (var (key, value) in inputs)
            result = result.Replace($"{{{key}}}", value, StringComparison.OrdinalIgnoreCase);

        if (currentRow is not null)
        {
            foreach (var (key, value) in currentRow.Fields)
                result = result.Replace($"{{{key}}}", value, StringComparison.Ordinal);
        }

        if (generatedByTable is not null)
        {
            foreach (var (tableKey, rows) in generatedByTable)
            {
                var first = rows.FirstOrDefault();
                if (first is null)
                    continue;
                foreach (var (field, value) in first.Fields)
                    result = result.Replace($"{{{tableKey}.{field}}}", value, StringComparison.Ordinal);
            }
        }

        return result;
    }
}
