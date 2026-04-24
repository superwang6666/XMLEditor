namespace GameDataEditor.Core.Models;

public class PatchFragment
{
    public string TableKey { get; set; } = string.Empty;
    public string PatchName { get; set; } = string.Empty;
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
    public List<XmlRow> Rows { get; set; } = new();
    public string BeginMarker => $"<!-- BEGIN_PATCH {PatchName} -->";
    public string EndMarker => $"<!-- END_PATCH {PatchName} -->";
}
