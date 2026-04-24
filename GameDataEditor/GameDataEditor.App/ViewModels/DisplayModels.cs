using GameDataEditor.Core.Models;

namespace GameDataEditor.App.ViewModels;

public class XmlTableDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DisplayName => string.IsNullOrWhiteSpace(TableKey) ? FileName : $"{FileName}  [{TableKey}]";
    public string RowNodeName { get; set; } = string.Empty;
    public int RowCount { get; set; }
    public string Headers { get; set; } = string.Empty;
    public string MaxIds { get; set; } = string.Empty;
}

public class TemplateDisplay
{
    public string TemplateId { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
}

public class TemplateDefaultValueRow
{
    public string TableKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
