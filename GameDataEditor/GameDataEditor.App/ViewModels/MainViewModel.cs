using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly LargeXmlScannerService _scanner = new();
    private readonly TemplateJsonService _templateJson = new();
    private readonly ExcelImportService _excelImport = new();
    private readonly TaskQueueExecutor _executor = new();
    private readonly XmlLineWriterService _writer = new();
    private TableDetectService _tableDetect = new(TableDetectService.DefaultRules());
    private readonly Dictionary<string, XmlTable> _tables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TaskTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _templateFilePaths = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressTemplateXmlLoad;
    private AppSettings _settings = new();
    private ConstantsConfig _constants = new();

    public ObservableCollection<XmlTableDisplay> XmlFiles { get; } = new();
    public RowsOutput Preview { get; } = new();
    public RowsOutput Added { get; } = new();
    public ObservableCollection<GenerationTask> Tasks { get; } = new();
    public ObservableCollection<TemplateDisplay> Templates { get; } = new();
    public ObservableCollection<string> Logs { get; } = new();
    public ObservableCollection<string> AvailableTables { get; } = new();
    public ObservableCollection<TableOperationRule> DesignerOperations { get; } = new();
    public ObservableCollection<ExcelMapping> DesignerExcelMappings { get; } = new();
    public ObservableCollection<RelationRule> DesignerRelations { get; } = new();
    public ObservableCollection<FieldDefaultRule> DesignerFieldDefaults { get; } = new();
    public ObservableCollection<IdRule> DesignerIdRules { get; } = new();
    public ObservableCollection<ManualInputRow> ManualInputs { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentMode))]
    [NotifyPropertyChangedFor(nameof(CurrentModeText))]
    [NotifyPropertyChangedFor(nameof(CurrentModeHelp))]
    [NotifyPropertyChangedFor(nameof(ModeCycleButtonText))]
    private string selectedTemplateId = "title";

    [ObservableProperty] private string designerTemplateId = string.Empty;
    [ObservableProperty] private string designerTemplateName = string.Empty;
    [ObservableProperty] private string designerDescription = string.Empty;
    [ObservableProperty] private string designerMode = "Add";
    [ObservableProperty] private string designerRequiredTables = string.Empty;
    [ObservableProperty] private string designerMainTable = string.Empty;
    [ObservableProperty] private string designerMainIdField = "ID";
    [ObservableProperty] private string templateJsonText = string.Empty;
    [ObservableProperty] private string patchPreviewText = string.Empty;
    [ObservableProperty] private string referencePreviewText = "导入 XML 后，这里会显示当前模板相关表的参考样例行。";
    [ObservableProperty] private string statusText = "新增制作模式就绪";
    [ObservableProperty] private bool useMixedTemplateMode;
    [ObservableProperty] private string xmlRootFolder = string.Empty;
    [ObservableProperty] private string activityName = string.Empty;
    [ObservableProperty] private string rewardRange = string.Empty;
    public PatchOptionsViewModel PatchOptions { get; } = new();

    public TemplateMode CurrentMode => GetSelectedTemplate()?.Mode ?? TemplateMode.Add;

    public string CurrentModeText => CurrentMode switch
    {
        TemplateMode.Modify => "修改模式 / Patch",
        TemplateMode.Mixed => "混合模式",
        _ => "新增制作模式"
    };

    public string ModeCycleButtonText => $"切换模式：{CurrentModeText}";

    public string CurrentModeHelp => CurrentMode switch
    {
        TemplateMode.Modify => "用于修改活动或已有配置。必须通过 BEGIN_PATCH / END_PATCH 标签定位区块。",
        TemplateMode.Mixed => "Excel 每行可通过 template / 模板 / 类型 / taskType 选择模板。",
        _ => "主要用于制作新物品。导入 XML 基础表和 Excel 后，预览会按表生成新增 XML 行。"
    };

    public MainViewModel()
    {
        LoadDefaultConfig();
    }
}

internal static class ObservableCollectionExtensions
{
    public static void ReplaceWith<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
            collection.Add(item);
    }
}

internal class AppSettings
{
    public string XmlRootFolder { get; set; } = string.Empty;
    public int ConstantValueSampleRows { get; set; } = 3;
}
