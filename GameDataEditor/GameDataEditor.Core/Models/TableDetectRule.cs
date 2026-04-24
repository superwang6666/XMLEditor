namespace GameDataEditor.Core.Models;

public class TableDetectRule
{
    public string TableKey { get; set; } = string.Empty;
    public string FileNameContains { get; set; } = string.Empty;
    public string RowNodeName { get; set; } = string.Empty;
}

public class TableDetectConfig
{
    public List<TableDetectRule> TableDetectRules { get; set; } = new();
}
