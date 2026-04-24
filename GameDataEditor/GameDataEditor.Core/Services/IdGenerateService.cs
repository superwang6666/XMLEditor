using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class IdGenerateService
{
    private readonly Dictionary<string, long> _nextValues = new(StringComparer.Ordinal);

    public long Next(XmlTable table, string fieldName, long step = 1, long? explicitStart = null)
    {
        var key = $"{table.TableKey}:{fieldName}";
        if (!_nextValues.TryGetValue(key, out var current))
        {
            var maxExisting = table.MaxIdsByField.GetValueOrDefault(fieldName);
            var maxAdded = table.AddedRows
                .Select(r => long.TryParse(r.Get(fieldName), out var id) ? id : 0)
                .DefaultIfEmpty(0)
                .Max();
            current = Math.Max(Math.Max(maxExisting, maxAdded), explicitStart.GetValueOrDefault(0));
        }

        current += step <= 0 ? 1 : step;
        _nextValues[key] = current;
        return current;
    }
}
