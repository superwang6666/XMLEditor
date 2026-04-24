using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;
using Microsoft.Win32;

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

    public ObservableCollection<XmlTableDisplay> XmlFiles { get; } = new();
    public ObservableCollection<XmlRow> PreviewRows { get; } = new();
    public ObservableCollection<XmlRow> AddedRows { get; } = new();
    public ObservableCollection<TableRowsDisplay> PreviewTableViews { get; } = new();
    public ObservableCollection<TableRowsDisplay> AddedTableViews { get; } = new();
    public ObservableCollection<GenerationTask> Tasks { get; } = new();
    public ObservableCollection<TemplateDisplay> Templates { get; } = new();
    public ObservableCollection<string> Logs { get; } = new();
    public ObservableCollection<string> PreviewColumns { get; } = new();
    public ObservableCollection<string> AddedColumns { get; } = new();
    public ObservableCollection<string> AvailableTables { get; } = new();
    public ObservableCollection<TableOperationRule> DesignerOperations { get; } = new();
    public ObservableCollection<ExcelMapping> DesignerExcelMappings { get; } = new();
    public ObservableCollection<RelationRule> DesignerRelations { get; } = new();
    public ObservableCollection<TemplateDefaultValueRow> DesignerDefaultValues { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentMode))]
    [NotifyPropertyChangedFor(nameof(CurrentModeText))]
    [NotifyPropertyChangedFor(nameof(CurrentModeHelp))]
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
    [ObservableProperty] private string statusText = "新增制作模式就绪";
    [ObservableProperty] private bool useMixedTemplateMode;

    public string CurrentMode => GetSelectedTemplate()?.Mode ?? "Add";

    public string CurrentModeText => CurrentMode switch
    {
        "Modify" => "修改模式 / Patch",
        "Mixed" => "混合模式",
        _ => "新增制作模式"
    };

    public string CurrentModeHelp => CurrentMode switch
    {
        "Modify" => "用于修改活动或已有配置。优先通过 BEGIN_PATCH / END_PATCH 标签定位区块。",
        "Mixed" => "Excel 每行可通过 template / 模板 / 类型 / taskType 选择模板。",
        _ => "主要用于制作新物品。导入 XML 基础表和 Excel 后，预览会按表生成新增 XML 行。"
    };

    public MainViewModel()
    {
        LoadDefaultConfig();
    }

    partial void OnSelectedTemplateIdChanged(string value)
    {
        LoadDesignerFromSelectedTemplate();
        OnPropertyChanged(nameof(CurrentMode));
        OnPropertyChanged(nameof(CurrentModeText));
        OnPropertyChanged(nameof(CurrentModeHelp));
    }

    [RelayCommand]
    private void SwitchToAddMode() => SelectFirstTemplateByMode("Add");

    [RelayCommand]
    private void SwitchToModifyMode() => SelectFirstTemplateByMode("Modify");

    [RelayCommand]
    private void SwitchToMixedMode() => SelectFirstTemplateByMode("Mixed");

    [RelayCommand]
    private void ImportXml()
    {
        var dialog = new OpenFileDialog { Filter = "XML files|*.xml|All files|*.*", Multiselect = true };
        if (dialog.ShowDialog() == true)
            LoadXmlFiles(dialog.FileNames);
    }

    [RelayCommand]
    private void ImportTemplates()
    {
        var dialog = new OpenFileDialog { Filter = "Template JSON|*.json|All files|*.*", Multiselect = true };
        if (dialog.ShowDialog() != true)
            return;

        foreach (var file in dialog.FileNames)
            AddTemplate(_templateJson.Load(file));
    }

    [RelayCommand]
    private void SaveTemplate()
    {
        ApplyDesignerToTemplate();
        if (GetSelectedTemplate() is not { } template)
            return;

        var dialog = new SaveFileDialog
        {
            Filter = "Template JSON|*.json|All files|*.*",
            FileName = $"{template.TemplateId}.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        _templateJson.Save(template, dialog.FileName);
        Log($"模板已保存：{dialog.FileName}");
    }

    [RelayCommand]
    private void ReloadTemplateJson()
    {
        if (_templateJson.TryDeserialize(TemplateJsonText, out var template, out var error))
        {
            AddTemplate(template);
            SelectedTemplateId = template.TemplateId;
            Log($"模板 JSON 已重新加载：{template.TemplateName}");
        }
        else
        {
            Log($"模板 JSON 错误：{error}");
        }
    }

    [RelayCommand]
    private void ApplyDesigner()
    {
        ApplyDesignerToTemplate();
        Log($"模板设计器已应用：{DesignerTemplateName}");
    }

    [RelayCommand]
    private void AddOperation() => DesignerOperations.Add(new TableOperationRule
    {
        OperationId = $"op_{DesignerOperations.Count + 1}",
        OperationType = CurrentMode == "Modify" ? "Modify" : "Add",
        TableKey = DesignerMainTable,
        IdField = DesignerMainIdField
    });

    [RelayCommand]
    private void AddExcelMapping() => DesignerExcelMappings.Add(new ExcelMapping
    {
        ExcelColumn = "column",
        InputKey = "column",
        TargetTable = DesignerMainTable,
        TargetField = "Field"
    });

    [RelayCommand]
    private void AddRelation() => DesignerRelations.Add(new RelationRule
    {
        SourceTable = DesignerMainTable,
        SourceField = DesignerMainIdField,
        TargetTable = DesignerMainTable,
        TargetField = DesignerMainIdField,
        RuleType = "Copy"
    });

    [RelayCommand]
    private void AddDefaultValue() => DesignerDefaultValues.Add(new TemplateDefaultValueRow
    {
        TableKey = DesignerMainTable,
        FieldName = "Field",
        Value = string.Empty
    });

    [RelayCommand]
    private void ImportExcel()
    {
        var dialog = new OpenFileDialog { Filter = "Excel files|*.xlsx;*.xlsm|All files|*.*" };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            var selectedTemplate = UseMixedTemplateMode ? null : SelectedTemplateId;
            var tasks = _excelImport.Import(dialog.FileName, _templates, selectedTemplate);
            Tasks.Clear();
            foreach (var task in tasks)
                Tasks.Add(task);
            Log($"已导入 Excel 任务：{tasks.Count} 条，模式：{(UseMixedTemplateMode ? "混合模板" : CurrentModeText)}");
        }
        catch (Exception ex)
        {
            Log($"导入 Excel 失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private void PreviewTasks()
    {
        AddedRows.Clear();
        AddedColumns.Clear();
        AddedTableViews.Clear();
        PatchPreviewText = string.Empty;

        foreach (var task in Tasks)
        {
            _executor.Preview(task, _tables);
            foreach (var row in task.PreviewAddedRows)
                AddedRows.Add(row);
            AppendPatchPreview(task.PreviewPatchFragments);
        }

        RefreshAddedColumns();
        Log($"预览完成：新增 {AddedRows.Count} 行，Patch {Tasks.Sum(t => t.PreviewPatchFragments.Count)} 个。");
    }

    [RelayCommand]
    private void ExecuteTasks()
    {
        AddedRows.Clear();
        AddedColumns.Clear();
        AddedTableViews.Clear();
        PatchPreviewText = string.Empty;
        var ok = _executor.Execute(Tasks, _tables, Log);
        foreach (var row in _tables.Values.SelectMany(t => t.AddedRows))
            AddedRows.Add(row);
        foreach (var fragment in _tables.Values.SelectMany(t => t.PatchFragments))
            AppendPatchPreview(new[] { fragment });
        RefreshAddedColumns();
        Log(ok ? "任务队列执行完成。" : "任务队列已因错误停止。");
    }

    [RelayCommand]
    private void Export()
    {
        var output = Path.Combine(AppContext.BaseDirectory, "export");
        _writer.ExportAll(_tables, output);
        Log($"已导出到：{output}");
    }

    public void LoadXmlFiles(IEnumerable<string> files)
    {
        foreach (var file in files.Where(File.Exists))
        {
            try
            {
                var firstPass = _scanner.Scan(file, Path.GetFileNameWithoutExtension(file).ToLowerInvariant(), previewLimit: 1, headerScanLimit: 1);
                var tableKey = _tableDetect.DetectTableKey(file, firstPass.RowNodeName);
                var table = _scanner.Scan(file, tableKey);
                _tables[table.TableKey] = table;
                UpsertTableDisplay(table);
                RefreshAvailableTables();
                RefreshPreviewRows();
                Log($"已加载 {table.FileName}，识别为 {table.TableKey}，共 {table.RowCount} 行。");
            }
            catch (Exception ex)
            {
                Log($"加载 XML 失败 {Path.GetFileName(file)}：{ex.Message}");
            }
        }
    }

    private void LoadDefaultConfig()
    {
        var baseDir = AppContext.BaseDirectory;
        _tableDetect = TableDetectService.FromJsonFile(Path.Combine(baseDir, "table_detect_rules.json"));

        foreach (var template in _templateJson.LoadFolder(Path.Combine(baseDir, "templates")))
            AddTemplate(template);

        if (_templates.Count == 0)
            AddTemplate(CreateFallbackTemplate());

        SelectFirstTemplateByMode("Add");
    }

    private void AddTemplate(TaskTemplate template)
    {
        if (string.IsNullOrWhiteSpace(template.TemplateId))
            return;

        _templates[template.TemplateId] = template;
        var existing = Templates.FirstOrDefault(t => t.TemplateId == template.TemplateId);
        if (existing is null)
            Templates.Add(new TemplateDisplay { TemplateId = template.TemplateId, TemplateName = template.TemplateName, Mode = template.Mode });
        else
        {
            existing.TemplateName = template.TemplateName;
            existing.Mode = template.Mode;
        }

        SelectedTemplateId = template.TemplateId;
        LoadDesignerFromSelectedTemplate();
    }

    private void LoadDesignerFromSelectedTemplate()
    {
        if (GetSelectedTemplate() is not { } template)
            return;

        DesignerTemplateId = template.TemplateId;
        DesignerTemplateName = template.TemplateName;
        DesignerDescription = template.Description;
        DesignerMode = template.Mode;
        DesignerRequiredTables = string.Join(", ", template.RequiredTables);
        DesignerMainTable = template.MainTable;
        DesignerMainIdField = template.MainIdField;

        DesignerOperations.Clear();
        foreach (var item in template.Operations)
            DesignerOperations.Add(item);

        DesignerExcelMappings.Clear();
        foreach (var item in template.ExcelMappings)
            DesignerExcelMappings.Add(item);

        DesignerRelations.Clear();
        foreach (var item in template.Relations)
            DesignerRelations.Add(item);

        DesignerDefaultValues.Clear();
        foreach (var (table, fields) in template.DefaultValues)
        {
            foreach (var (field, value) in fields)
                DesignerDefaultValues.Add(new TemplateDefaultValueRow { TableKey = table, FieldName = field, Value = value });
        }

        TemplateJsonText = _templateJson.Serialize(template);
    }

    private void ApplyDesignerToTemplate()
    {
        var template = GetSelectedTemplate() ?? new TaskTemplate();
        template.TemplateId = DesignerTemplateId.Trim();
        template.TemplateName = DesignerTemplateName.Trim();
        template.Description = DesignerDescription;
        template.Mode = string.IsNullOrWhiteSpace(DesignerMode) ? "Add" : DesignerMode.Trim();
        template.RequiredTables = SplitCsv(DesignerRequiredTables);
        template.MainTable = DesignerMainTable.Trim();
        template.MainIdField = string.IsNullOrWhiteSpace(DesignerMainIdField) ? "ID" : DesignerMainIdField.Trim();
        template.Operations = DesignerOperations.ToList();
        template.ExcelMappings = DesignerExcelMappings.ToList();
        template.Relations = DesignerRelations.ToList();
        template.DefaultValues = DesignerDefaultValues
            .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
            .GroupBy(v => v.TableKey)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(v => v.FieldName, v => v.Value ?? string.Empty, StringComparer.Ordinal),
                StringComparer.Ordinal);

        AddTemplate(template);
        TemplateJsonText = _templateJson.Serialize(template);
    }

    private void SelectFirstTemplateByMode(string mode)
    {
        var template = _templates.Values.FirstOrDefault(t => string.Equals(t.Mode, mode, StringComparison.OrdinalIgnoreCase));
        if (template is null)
        {
            Log($"没有找到 {mode} 模式模板。可以导入模板 JSON，或在模板设计器修改当前模板 Mode。");
            return;
        }

        SelectedTemplateId = template.TemplateId;
        Log($"已切换到：{CurrentModeText}（{template.TemplateName}）");
    }

    private TaskTemplate? GetSelectedTemplate() =>
        _templates.TryGetValue(SelectedTemplateId, out var template) ? template : null;

    private void UpsertTableDisplay(XmlTable table)
    {
        var existing = XmlFiles.FirstOrDefault(f => f.TableKey == table.TableKey);
        var display = new XmlTableDisplay
        {
            TableKey = table.TableKey,
            FileName = table.FileName,
            RowNodeName = table.RowNodeName,
            RowCount = table.RowCount,
            Headers = string.Join(", ", table.Headers),
            MaxIds = string.Join(", ", table.MaxIdsByField.Select(p => $"{p.Key}:{p.Value}"))
        };

        if (existing is not null)
            XmlFiles.Remove(existing);
        XmlFiles.Add(display);
    }

    private void RefreshAvailableTables()
    {
        AvailableTables.Clear();
        foreach (var tableKey in _tables.Keys.OrderBy(k => k))
            AvailableTables.Add(tableKey);
    }

    private void RefreshPreviewRows()
    {
        PreviewRows.Clear();
        PreviewColumns.Clear();
        PreviewTableViews.Clear();

        var columns = new List<string>();
        foreach (var table in _tables.Values.OrderBy(t => t.TableKey))
        {
            foreach (var header in table.Headers)
            {
                if (!columns.Contains(header, StringComparer.Ordinal))
                    columns.Add(header);
            }

            foreach (var row in table.PreviewRows)
                PreviewRows.Add(row);

            AddTableView(PreviewTableViews, table.TableKey, table.Headers, table.PreviewRows);
        }

        foreach (var column in columns)
            PreviewColumns.Add(column);
    }

    private void RefreshAddedColumns()
    {
        AddedColumns.Clear();
        AddedTableViews.Clear();
        var columns = AddedRows.SelectMany(r => r.Fields.Keys).Distinct(StringComparer.Ordinal).ToList();
        foreach (var column in columns)
            AddedColumns.Add(column);

        foreach (var group in AddedRows.GroupBy(r => string.IsNullOrWhiteSpace(r.SourceTableKey) ? "(unknown)" : r.SourceTableKey).OrderBy(g => g.Key))
        {
            var table = _tables.GetValueOrDefault(group.Key);
            AddTableView(AddedTableViews, group.Key, table?.Headers ?? columns, group.ToList());
        }
    }

    private static void AddTableView(ObservableCollection<TableRowsDisplay> target, string tableKey, IEnumerable<string> preferredColumns, IEnumerable<XmlRow> rows)
    {
        var view = new TableRowsDisplay
        {
            TableKey = tableKey,
            Title = $"{tableKey} ({rows.Count()} 行)"
        };

        var columns = preferredColumns.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).ToList();
        foreach (var extra in rows.SelectMany(r => r.Fields.Keys).Where(c => !columns.Contains(c, StringComparer.Ordinal)))
            columns.Add(extra);

        foreach (var column in columns)
            view.Columns.Add(column);
        foreach (var row in rows)
            view.Rows.Add(row);
        target.Add(view);
    }

    private void AppendPatchPreview(IEnumerable<PatchFragment> fragments)
    {
        var builder = new StringBuilder(PatchPreviewText);
        foreach (var fragment in fragments)
        {
            var table = _tables.GetValueOrDefault(fragment.TableKey);
            builder.AppendLine(fragment.BeginMarker);
            foreach (var row in fragment.Rows)
                builder.AppendLine(_writer.BuildElementLine(row, table?.Headers ?? row.Fields.Keys.ToList()));
            builder.AppendLine(fragment.EndMarker);
        }

        PatchPreviewText = builder.ToString();
    }

    private void Log(string message)
    {
        Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
        StatusText = message;
    }

    private static List<string> SplitCsv(string raw) =>
        raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static TaskTemplate CreateFallbackTemplate() => new()
    {
        TemplateId = "empty",
        TemplateName = "空模板",
        Mode = "Add"
    };
}
