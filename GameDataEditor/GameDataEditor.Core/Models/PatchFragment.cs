namespace GameDataEditor.Core.Models;

public class PatchFragment
{
    public string TableKey { get; set; } = string.Empty;
    public string PatchName { get; set; } = string.Empty;
    public int? SourceStartLine { get; set; }
    public int? SourceEndLine { get; set; }
    public bool IsDelete { get; set; }
    public List<XmlRow> Rows { get; set; } = new();
    public string BeginMarker => $"<!-- BEGIN_PATCH {PatchName} -->";
    public string EndMarker => $"<!-- END_PATCH {PatchName} -->";
}
