using GameDataEditor.Core.Models;

namespace GameDataEditor.App.ViewModels;

public class XmlTableDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string RowNodeName { get; set; } = string.Empty;
    public int RowCount { get; set; }
    public string Headers { get; set; } = string.Empty;
    public string MaxIds { get; set; } = string.Empty;
}

public class XmlRowDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string NodeName { get; set; } = string.Empty;
    public int? Line { get; set; }
    public string Fields { get; set; } = string.Empty;

    public static XmlRowDisplay FromRow(XmlRow row) => new()
    {
        TableKey = row.SourceTableKey,
        NodeName = row.NodeName,
        Line = row.SourceLineNumber,
        Fields = string.Join("  ", row.Fields.Select(p => $"{p.Key}={p.Value}"))
    };
}

public class TemplateDisplay
{
    public string TemplateId { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
}
