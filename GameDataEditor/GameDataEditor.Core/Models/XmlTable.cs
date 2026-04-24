namespace GameDataEditor.Core.Models;

public class XmlTable
{
    public string TableKey { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string RowNodeName { get; set; } = string.Empty;
    public List<string> Headers { get; set; } = new();
    public List<XmlRow> PreviewRows { get; set; } = new();
    public List<XmlRow> AddedRows { get; set; } = new();
    public List<PatchFragment> PatchFragments { get; set; } = new();
    public int RowCount { get; set; }
    public Dictionary<string, long> MaxIdsByField { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> UniqueIndexes { get; set; } = new(StringComparer.Ordinal);
}
