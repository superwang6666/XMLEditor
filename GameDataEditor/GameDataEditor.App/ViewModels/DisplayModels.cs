using GameDataEditor.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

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

public partial class TemplateDisplay : ObservableObject
{
    public string TemplateId { get; set; } = string.Empty;
    [ObservableProperty] private string templateName = string.Empty;
    [ObservableProperty] private string mode = string.Empty;
}


public partial class ManualInputRow : ObservableObject
{
    public string InputKey { get; set; } = string.Empty;
    public string ExcelColumn { get; set; } = string.Empty;
    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    [ObservableProperty] private string referenceValue = string.Empty;
    public bool Required { get; set; }
    public string Value { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOptions))]
    [NotifyPropertyChangedFor(nameof(HasNoOptions))]
    private IReadOnlyList<string> options = Array.Empty<string>();
    public bool HasOptions => Options.Count > 0;
    public bool HasNoOptions => !HasOptions;
}

public partial class PatchOptionsViewModel : ObservableObject
{
    [ObservableProperty] private string markerFormat = "ChineseName";
    [ObservableProperty] private bool useMarkerFirst = true;
    [ObservableProperty] private bool allowLineRangeFallback = true;
    [ObservableProperty] private bool allowAppendRows = true;
    [ObservableProperty] private bool allowDeleteRows;
    [ObservableProperty] private bool allowRenameNode;

    public void LoadFrom(PatchTemplateOptions? options)
    {
        var o = options ?? new PatchTemplateOptions();
        MarkerFormat = o.MarkerFormat;
        UseMarkerFirst = o.UseMarkerFirst;
        AllowLineRangeFallback = o.FallbackToLineRange;
        AllowAppendRows = o.AllowAppendRows;
        AllowDeleteRows = o.AllowDeleteRows;
        AllowRenameNode = o.AllowRenameNode;
    }

    public void Reset()
    {
        MarkerFormat = "ChineseName";
        UseMarkerFirst = true;
        AllowLineRangeFallback = true;
        AllowAppendRows = true;
        AllowDeleteRows = false;
        AllowRenameNode = false;
    }

    public PatchTemplateOptions ToModel() => new()
    {
        MarkerFormat = MarkerFormat,
        UseMarkerFirst = true,
        FallbackToLineRange = AllowLineRangeFallback,
        AllowAppendRows = AllowAppendRows,
        AllowDeleteRows = AllowDeleteRows,
        AllowRenameNode = AllowRenameNode
    };
}

public class RowsOutput
{
    public ObservableCollection<XmlRow> Rows { get; } = new();
    public ObservableCollection<string> Columns { get; } = new();
    public ObservableCollection<TableRowsDisplay> TableViews { get; } = new();

    public void Clear()
    {
        Rows.Clear();
        Columns.Clear();
        TableViews.Clear();
    }
}

public class TableRowsDisplay
{
    public string TableKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ObservableCollection<XmlRow> Rows { get; } = new();
    public ObservableCollection<string> Columns { get; } = new();
}
