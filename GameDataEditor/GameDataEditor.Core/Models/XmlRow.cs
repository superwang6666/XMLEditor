namespace GameDataEditor.Core.Models;

public class XmlRow
{
    public string NodeName { get; set; } = string.Empty;
    public Dictionary<string, string> Fields { get; set; } = new(StringComparer.Ordinal);
    public bool IsNew { get; set; }
    public string SourceTableKey { get; set; } = string.Empty;
    public int? SourceLineNumber { get; set; }

    public string Get(string fieldName) => Fields.TryGetValue(fieldName, out var value) ? value : string.Empty;

    public void Set(string fieldName, string? value) => Fields[fieldName] = value ?? string.Empty;
}
