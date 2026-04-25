using GameDataEditor.Core.Models;
using System.Collections.ObjectModel;

namespace GameDataEditor.App.ViewModels;

public class XmlTableDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DisplayName => FileName;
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

public class LockedFieldRow
{
    public string TableKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
}

public class ManualInputRow
{
    public string InputKey { get; set; } = string.Empty;
    public string ExcelColumn { get; set; } = string.Empty;
    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    public string ReferenceValue { get; set; } = string.Empty;
    public bool Required { get; set; }
    public string Value { get; set; } = string.Empty;
}

public class TableRowsDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ObservableCollection<XmlRow> Rows { get; } = new();
    public ObservableCollection<string> Columns { get; } = new();
}
