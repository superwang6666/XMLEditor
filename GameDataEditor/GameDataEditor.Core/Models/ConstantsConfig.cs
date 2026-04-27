namespace GameDataEditor.Core.Models;

public class ConstantsConfig
{
    public Dictionary<string, FieldEnumConfig> FieldEnums { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, LoopTableConfig> LoopTables { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, TierTableConfig> TierTables { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class FieldEnumConfig
{
    public string Description { get; set; } = string.Empty;
    public string AppliesTo { get; set; } = string.Empty;
    public List<FieldEnumOption> Options { get; set; } = new();
}

public class FieldEnumOption
{
    public string Label { get; set; } = string.Empty;
    public Dictionary<string, string> Values { get; set; } = new(StringComparer.Ordinal);
}

public class LoopTableConfig
{
    public string Description { get; set; } = string.Empty;
    public string KeyField { get; set; } = string.Empty;
    public List<LoopTableRow> Rows { get; set; } = new();
}

public class LoopTableRow
{
    public string Key { get; set; } = string.Empty;
    public Dictionary<string, string> Values { get; set; } = new(StringComparer.Ordinal);
}

public class TierTableConfig
{
    public string Description { get; set; } = string.Empty;
    public List<TierTableRow> Rows { get; set; } = new();
}

public class TierTableRow
{
    public string Tier { get; set; } = string.Empty;
    public Dictionary<string, string> Values { get; set; } = new(StringComparer.Ordinal);
}
