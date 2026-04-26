using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameDataEditor.Core.Enums;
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
    private readonly Dictionary<string, string> _templateFilePaths = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressTemplateXmlLoad;
    private AppSettings _settings = new();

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
    public ObservableCollection<IdRule> DesignerIdRules { get; } = new();
    public ObservableCollection<FormulaRule> DesignerFormulaRules { get; } = new();
    public ObservableCollection<LockedFieldRow> DesignerLockedFields { get; } = new();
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
    [ObservableProperty] private string patchMarkerFormat = "ChineseName";
    [ObservableProperty] private bool patchUseMarkerFirst = true;
    [ObservableProperty] private bool patchAllowLineRangeFallback = true;
    [ObservableProperty] private bool patchAllowAppendRows = true;
    [ObservableProperty] private bool patchAllowDeleteRows;
    [ObservableProperty] private bool patchAllowRenameNode;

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

    partial void OnSelectedTemplateIdChanged(string value)
    {
        LoadDesignerFromSelectedTemplate();
        if (!_suppressTemplateXmlLoad)
            LoadXmlFilesForSelectedTemplate();

        NotifyModeProperties();
    }

    [RelayCommand]
    private void CycleMode()
    {
        var nextMode = CurrentMode switch
        {
            TemplateMode.Add => TemplateMode.Modify,
            TemplateMode.Modify => TemplateMode.Mixed,
            _ => TemplateMode.Add
        };
        SelectFirstTemplateByMode(nextMode);
    }

    [RelayCommand]
    private void RemoveTask(GenerationTask? task)
    {
        if (task is null)
            return;

        Tasks.Remove(task);
        ResequenceTasks();
        Log($"已关闭任务：{task.TaskName}");
    }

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
            AddTemplate(_templateJson.Load(file), file);
    }

    [RelayCommand]
    private void NewTemplate()
    {
        var dialog = new OpenFileDialog { Filter = "XML files|*.xml|All files|*.*", Multiselect = true };
        if (dialog.ShowDialog() != true)
            return;

        var loadedTables = LoadXmlFiles(dialog.FileNames);
        CreateTemplateFromXmlTables(loadedTables);
    }

    [RelayCommand]
    private void DeleteTemplate()
    {
        if (string.IsNullOrWhiteSpace(SelectedTemplateId) || !_templates.TryGetValue(SelectedTemplateId, out var template))
        {
            Log("没有可删除的模板。");
            return;
        }

        var deletedId = template.TemplateId;
        var deletedName = template.TemplateName;
        var deletedPath = _templateFilePaths.GetValueOrDefault(deletedId);
        RemoveTemplate(deletedId);
        DeleteUserTemplateFile(deletedId, deletedPath);

        if (Templates.Count > 0)
        {
            SelectedTemplateId = Templates[0].TemplateId;
            LoadDesignerFromSelectedTemplate();
        }
        else
        {
            SelectedTemplateId = string.Empty;
            ClearDesigner();
        }

        Log($"已从当前列表删除模板：{deletedName}（{deletedId}）。磁盘上的 JSON 文件不会被自动删除。");
    }

    [RelayCommand]
    private void SaveTemplate()
    {
        ApplyDesignerToTemplate();
        if (GetSelectedTemplate() is not { } template)
            return;

        var templateFolder = GetUserTemplateFolder();
        Directory.CreateDirectory(templateFolder);
        var dialog = new SaveFileDialog
        {
            Filter = "Template JSON|*.json|All files|*.*",
            FileName = $"{template.TemplateId}.json",
            InitialDirectory = templateFolder
        };

        if (dialog.ShowDialog() != true)
            return;

        _templateJson.Save(template, dialog.FileName);
        _templateFilePaths[template.TemplateId] = dialog.FileName;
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
    private void AddManualTask()
    {
        ApplyDesignerToTemplate();
        if (GetSelectedTemplate() is not { } template)
        {
            Log("请先选择模板。");
            return;
        }

        var missing = ManualInputs.Where(i => i.Required && string.IsNullOrWhiteSpace(i.Value)).Select(i => i.InputKey).ToList();
        if (missing.Count > 0)
        {
            Log($"快速填表缺少必填项：{string.Join(", ", missing)}");
            return;
        }

        var task = new GenerationTask
        {
            Sequence = Tasks.Count + 1,
            TemplateId = template.TemplateId,
            Template = template,
            TaskName = string.IsNullOrWhiteSpace(ActivityName) ? $"{template.TemplateName}-{Tasks.Count + 1}" : ActivityName.Trim(),
            Inputs = BuildUserInputs()
        };
        Tasks.Add(task);
        Log($"已添加任务：{task.TaskName}");
    }

    [RelayCommand]
    private void AddOperation() => DesignerOperations.Add(new TableOperationRule
    {
        OperationId = $"op_{DesignerOperations.Count + 1}",
        OperationType = CurrentMode == TemplateMode.Modify ? OperationType.Modify : OperationType.Add,
        TableKey = DesignerMainTable,
        IdField = DesignerMainIdField,
        LoopStartInputKey = WellKnownInputKeys.RewardStart,
        LoopEndInputKey = WellKnownInputKeys.RewardEnd
    });

    [RelayCommand]
    private void AddExcelMapping() => DesignerExcelMappings.Add(new ExcelMapping
    {
        ExcelColumn = "column",
        InputKey = "column",
        TargetTable = DesignerMainTable,
        TargetField = "Field",
        DefaultValue = string.Empty
    });

    [RelayCommand]
    private void AddRelation() => DesignerRelations.Add(new RelationRule
    {
        SourceTable = DesignerMainTable,
        SourceField = DesignerMainIdField,
        TargetTable = DesignerMainTable,
        TargetField = DesignerMainIdField,
        RuleType = RuleType.Copy
    });

    [RelayCommand]
    private void AddDefaultValue() => DesignerDefaultValues.Add(new TemplateDefaultValueRow
    {
        TableKey = DesignerMainTable,
        FieldName = "Field",
        Value = string.Empty
    });

    [RelayCommand]
    private void AddIdRule() => DesignerIdRules.Add(new IdRule
    {
        TableKey = DesignerMainTable,
        FieldName = DesignerMainIdField,
        Mode = "AutoIncrement",
        Step = 1
    });

    [RelayCommand]
    private void AddFormulaRule() => DesignerFormulaRules.Add(new FormulaRule
    {
        TargetTable = DesignerMainTable,
        TargetField = "Field",
        Expression = "{activityName}"
    });

    [RelayCommand]
    private void AddLockedField() => DesignerLockedFields.Add(new LockedFieldRow
    {
        TableKey = DesignerMainTable,
        FieldName = "Field"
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
            {
                MergeUserInputs(task.Inputs);
                Tasks.Add(task);
            }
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
        EnsureManualTaskForPreview();
        ApplyUserInputsToTasks();
        AddedRows.Clear();
        AddedColumns.Clear();
        AddedTableViews.Clear();
        PatchPreviewText = string.Empty;

        if (Tasks.Count == 0)
        {
            Log("没有可预览的任务。请先快速填表并添加任务，或导入 Excel。");
            return;
        }

        _executor.PreviewQueue(Tasks, _tables, Log);
        foreach (var task in Tasks.OrderBy(t => t.Sequence))
        {
            LogTaskMessages(task, task.Messages);
            foreach (var row in task.PreviewAddedRows)
                AddedRows.Add(row);
            AppendPatchPreview(task.PreviewPatchFragments);
        }

        RefreshAddedColumns();
        Log($"预览完成：新增 {AddedRows.Count} 行，Patch {Tasks.Sum(t => t.PreviewPatchFragments.Count)} 个。");
        if (AddedRows.Count == 0 && Tasks.All(t => t.PreviewPatchFragments.Count == 0))
            Log("预览没有生成任何行。请检查 XML 是否导入、模板参与表是否匹配、快速填表必填项是否完整。");
    }

    [RelayCommand]
    private void ExecuteTasks()
    {
        EnsureManualTaskForPreview();
        ApplyUserInputsToTasks();
        AddedRows.Clear();
        AddedColumns.Clear();
        AddedTableViews.Clear();
        PatchPreviewText = string.Empty;

        if (Tasks.Count == 0)
        {
            Log("没有可执行的任务。请先快速填表并添加任务，或导入 Excel。");
            return;
        }

        var ok = _executor.Execute(Tasks, _tables, Log);
        foreach (var task in Tasks)
            LogTaskMessages(task, task.Messages);
        foreach (var row in _tables.Values.SelectMany(t => t.AddedRows))
            AddedRows.Add(row);
        foreach (var fragment in _tables.Values.SelectMany(t => t.PatchFragments))
            AppendPatchPreview(new[] { fragment });
        RefreshAddedColumns();
        Log(ok ? "任务队列执行完成。" : "任务队列已因错误停止，未写入本次新数据。");
    }

    [RelayCommand]
    private void Export()
    {
        var output = Path.Combine(AppContext.BaseDirectory, "export");
        _writer.ExportAll(_tables, output);
        Log($"已导出到：{output}");
    }

    public List<XmlTable> LoadXmlFiles(IEnumerable<string> files)
    {
        var loadedTables = new List<XmlTable>();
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
                RefreshManualInputSamples();
                RefreshReferencePreview();
                Log($"已加载 {table.FileName}，识别为 {table.TableKey}，共 {table.RowCount} 行。");
                loadedTables.Add(table);
            }
            catch (Exception ex)
            {
                Log($"加载 XML 失败 {Path.GetFileName(file)}：{ex.Message}");
            }
        }

        return loadedTables;
    }

    private void CreateTemplateFromXmlTables(IReadOnlyCollection<XmlTable> tables)
    {
        if (tables.Count == 0)
            return;

        var tableKeys = tables.Select(t => t.TableKey).Distinct(StringComparer.Ordinal).ToList();
        var mainTable = tables.First();
        var idBase = $"custom_{DateTime.Now:yyyyMMdd_HHmmss}";
        var template = new TaskTemplate
        {
            TemplateId = idBase,
            TemplateName = $"{Path.GetFileNameWithoutExtension(mainTable.FileName)}模板",
            Description = $"由导入 XML 创建：{string.Join(", ", tables.Select(t => t.FileName))}",
            Mode = TemplateMode.Add,
            SourceXmlFiles = tables.Select(t => t.FilePath).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RequiredTables = tableKeys,
            MainTable = mainTable.TableKey,
            MainIdField = ResolveIdField(mainTable),
            Operations = tables.Select((table, index) => new TableOperationRule
            {
                OperationId = $"op_{index + 1}",
                OperationType = OperationType.Add,
                TableKey = table.TableKey,
                RowNodeName = table.RowNodeName,
                RowCount = 1,
                IdField = ResolveIdField(table)
            }).ToList(),
            PatchOptions = new PatchTemplateOptions()
        };

        AddTemplate(template);
        SaveTemplateToUserFolder(template);
        Log($"已根据导入 XML 创建模板：{template.TemplateName}（{template.TemplateId}）。");
    }

    private void LoadXmlFilesForSelectedTemplate()
    {
        if (GetSelectedTemplate() is not { SourceXmlFiles.Count: > 0 } template)
            return;

        var files = template.SourceXmlFiles
            .Select(ResolveTemplateXmlPath)
            .OfType<string>()
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var missingCount = template.SourceXmlFiles.Count - files.Count;
        if (files.Count > 0)
        {
            LoadXmlFiles(files);
            AutoFillConstantDefaultsAndLocks(template);
            LoadDesignerFromSelectedTemplate();
            Log($"已为模板自动加载 XML：{template.TemplateName}（{files.Count} 个文件）。");
        }

        if (missingCount > 0)
            Log($"模板 {template.TemplateName} 有 {missingCount} 个 XML 文件路径不存在，请重新新建或保存模板。");
    }

    private void AutoFillConstantDefaultsAndLocks(TaskTemplate template)
    {
        var sampleSize = Math.Max(2, _settings.ConstantValueSampleRows);
        var relevantTables = template.RequiredTables
            .Concat(template.Operations.Select(o => o.TableKey))
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var added = 0;
        foreach (var tableKey in relevantTables)
        {
            if (!_tables.TryGetValue(tableKey, out var table))
                continue;

            var sampleRows = table.PreviewRows.Take(sampleSize).ToList();
            if (sampleRows.Count < 2)
                continue;

            foreach (var field in table.Headers
                         .Concat(sampleRows.SelectMany(r => r.Fields.Keys))
                         .Where(f => !string.IsNullOrWhiteSpace(f))
                         .Distinct(StringComparer.Ordinal))
            {
                if (IsGeneratedOrUserInputField(template, tableKey, field))
                    continue;

                var values = sampleRows
                    .Select(row => row.Fields.TryGetValue(field, out var value) ? value : null)
                    .ToList();
                if (values.Any(value => string.IsNullOrWhiteSpace(value)))
                    continue;

                var distinctValues = values.Distinct(StringComparer.Ordinal).ToList();
                if (distinctValues.Count != 1)
                    continue;

                if (!template.DefaultValues.TryGetValue(tableKey, out var defaults))
                    template.DefaultValues[tableKey] = defaults = new Dictionary<string, string>(StringComparer.Ordinal);

                var hadDefault = defaults.ContainsKey(field);
                defaults.TryAdd(field, distinctValues[0]!);

                if (!template.LockedFields.TryGetValue(tableKey, out var lockedFields))
                    template.LockedFields[tableKey] = lockedFields = new List<string>();

                if (!lockedFields.Contains(field, StringComparer.Ordinal))
                {
                    lockedFields.Add(field);
                    added++;
                }
                else if (!hadDefault)
                {
                    added++;
                }
            }
        }

        if (added > 0)
            Log($"已从 XML 前 {sampleSize} 行自动识别默认且锁定字段：{added} 个。");
    }

    private static bool IsGeneratedOrUserInputField(TaskTemplate template, string tableKey, string field)
    {
        if (field.Equals(template.MainIdField, StringComparison.OrdinalIgnoreCase) ||
            field.Equals("ID", StringComparison.OrdinalIgnoreCase) ||
            field.EndsWith("id", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return template.IdRules.Any(r => r.TableKey == tableKey && r.FieldName == field)
            || template.Operations.Any(o => o.TableKey == tableKey && (o.IdField == field || o.LoopField == field))
            || template.ExcelMappings.Any(m => m.TargetTable == tableKey && m.TargetField == field)
            || template.Relations.Any(r => r.TargetTable == tableKey && r.TargetField == field)
            || template.FormulaRules.Any(r => r.TargetTable == tableKey && r.TargetField == field);
    }

    private static string ResolveIdField(XmlTable table)
    {
        if (table.MaxIdsByField.Count > 0)
            return table.MaxIdsByField.Keys.First();

        return table.Headers.FirstOrDefault(h => string.Equals(h, "ID", StringComparison.OrdinalIgnoreCase))
            ?? table.Headers.FirstOrDefault(h => h.EndsWith("id", StringComparison.OrdinalIgnoreCase))
            ?? "ID";
    }

    private void LoadDefaultConfig()
    {
        var baseDir = AppContext.BaseDirectory;
        _settings = LoadAppSettings(Path.Combine(baseDir, "appsettings.json"));
        XmlRootFolder = ResolveConfiguredXmlRoot(_settings.XmlRootFolder, baseDir);
        _tableDetect = TableDetectService.FromJsonFile(Path.Combine(baseDir, "table_detect_rules.json"));

        _suppressTemplateXmlLoad = true;
        LoadTemplatesFromFolder(Path.Combine(baseDir, "templates"));

        LoadTemplatesFromFolder(GetUserTemplateFolder());
        _suppressTemplateXmlLoad = false;

        if (_templates.Count == 0)
            AddTemplate(CreateFallbackTemplate());

        SelectFirstTemplateByMode(TemplateMode.Add);
        LoadXmlFilesForSelectedTemplate();
    }

    private static AppSettings LoadAppSettings(string path)
    {
        if (!File.Exists(path))
            return new AppSettings();

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(
                File.ReadAllText(path, Encoding.UTF8),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    private static string ResolveConfiguredXmlRoot(string configuredPath, string baseDir)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
            return string.Empty;

        return Path.GetFullPath(Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(baseDir, configuredPath));
    }

    private string? ResolveTemplateXmlPath(string templatePath)
    {
        if (File.Exists(templatePath))
            return templatePath;

        if (string.IsNullOrWhiteSpace(XmlRootFolder) || !Directory.Exists(XmlRootFolder))
            return null;

        var fileName = Path.GetFileName(templatePath);
        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        var directPath = Path.Combine(XmlRootFolder, fileName);
        if (File.Exists(directPath))
            return directPath;

        return Directory.EnumerateFiles(XmlRootFolder, fileName, SearchOption.AllDirectories).FirstOrDefault();
    }

    private static string GetUserTemplateFolder() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GameDataEditor",
            "templates");

    private void LoadTemplatesFromFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (var file in Directory.GetFiles(folder, "*.json"))
            AddTemplate(_templateJson.Load(file), file);
    }

    private void AddTemplate(TaskTemplate template, string? filePath = null)
    {
        if (string.IsNullOrWhiteSpace(template.TemplateId))
            return;

        _templates[template.TemplateId] = template;
        if (!string.IsNullOrWhiteSpace(filePath))
            _templateFilePaths[template.TemplateId] = filePath;
        var existing = Templates.FirstOrDefault(t => t.TemplateId == template.TemplateId);
        if (existing is null)
            Templates.Add(new TemplateDisplay { TemplateId = template.TemplateId, TemplateName = template.TemplateName, Mode = template.Mode.ToString() });
        else
        {
            existing.TemplateName = template.TemplateName;
            existing.Mode = template.Mode.ToString();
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
        DesignerMode = template.Mode.ToString();
        DesignerRequiredTables = string.Join(", ", template.RequiredTables);
        DesignerMainTable = template.MainTable;
        DesignerMainIdField = template.MainIdField;

        DesignerOperations.ReplaceWith(template.Operations);
        DesignerExcelMappings.ReplaceWith(template.ExcelMappings);
        DesignerRelations.ReplaceWith(template.Relations);
        DesignerIdRules.ReplaceWith(template.IdRules);
        DesignerFormulaRules.ReplaceWith(template.FormulaRules);
        RefreshManualInputs(template);

        DesignerDefaultValues.Clear();
        foreach (var (table, fields) in template.DefaultValues)
        {
            foreach (var (field, value) in fields)
                DesignerDefaultValues.Add(new TemplateDefaultValueRow { TableKey = table, FieldName = field, Value = value });
        }

        DesignerLockedFields.Clear();
        foreach (var (table, fields) in template.LockedFields)
        {
            foreach (var field in fields)
                DesignerLockedFields.Add(new LockedFieldRow { TableKey = table, FieldName = field });
        }

        var patch = template.PatchOptions ?? new PatchTemplateOptions();
        PatchMarkerFormat = patch.MarkerFormat;
        PatchUseMarkerFirst = patch.UseMarkerFirst;
        PatchAllowLineRangeFallback = patch.FallbackToLineRange;
        PatchAllowAppendRows = patch.AllowAppendRows;
        PatchAllowDeleteRows = patch.AllowDeleteRows;
        PatchAllowRenameNode = patch.AllowRenameNode;

        TemplateJsonText = _templateJson.Serialize(template);
        RefreshReferencePreview();
    }

    private void ClearDesigner()
    {
        DesignerTemplateId = string.Empty;
        DesignerTemplateName = string.Empty;
        DesignerDescription = string.Empty;
        DesignerMode = TemplateMode.Add.ToString();
        DesignerRequiredTables = string.Empty;
        DesignerMainTable = string.Empty;
        DesignerMainIdField = "ID";
        DesignerOperations.Clear();
        DesignerExcelMappings.Clear();
        DesignerRelations.Clear();
        DesignerIdRules.Clear();
        DesignerFormulaRules.Clear();
        DesignerDefaultValues.Clear();
        DesignerLockedFields.Clear();
        ManualInputs.Clear();
        PatchMarkerFormat = "ChineseName";
        PatchUseMarkerFirst = true;
        PatchAllowLineRangeFallback = true;
        PatchAllowAppendRows = true;
        PatchAllowDeleteRows = false;
        PatchAllowRenameNode = false;
        TemplateJsonText = string.Empty;
        ReferencePreviewText = "请选择模板。";
        NotifyModeProperties();
    }

    private void MergeDesignerDefaultsAndLocks()
    {
        foreach (var row in DesignerDefaultValues
                     .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
                     .ToList())
        {
            if (DesignerLockedFields.Any(v =>
                    string.Equals(v.TableKey, row.TableKey, StringComparison.Ordinal) &&
                    string.Equals(v.FieldName, row.FieldName, StringComparison.Ordinal)))
                continue;

            DesignerLockedFields.Add(new LockedFieldRow { TableKey = row.TableKey, FieldName = row.FieldName });
        }

        foreach (var row in DesignerLockedFields
                     .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
                     .ToList())
        {
            if (DesignerDefaultValues.Any(v =>
                    string.Equals(v.TableKey, row.TableKey, StringComparison.Ordinal) &&
                    string.Equals(v.FieldName, row.FieldName, StringComparison.Ordinal)))
                continue;

            DesignerDefaultValues.Add(new TemplateDefaultValueRow
            {
                TableKey = row.TableKey,
                FieldName = row.FieldName,
                Value = GetManualInputReferenceValue(row.TableKey, row.FieldName)
            });
        }
    }

    private void ApplyDesignerToTemplate()
    {
        var previousTemplateId = SelectedTemplateId;
        var template = GetSelectedTemplate() ?? new TaskTemplate();
        template.TemplateId = DesignerTemplateId.Trim();
        if (string.IsNullOrWhiteSpace(template.TemplateId))
        {
            Log("模板 ID 不能为空。");
            return;
        }

        if (!string.Equals(previousTemplateId, template.TemplateId, StringComparison.OrdinalIgnoreCase))
            RemoveTemplate(previousTemplateId);

        template.TemplateName = DesignerTemplateName.Trim();
        template.Description = DesignerDescription;
        template.Mode = Enum.TryParse<TemplateMode>(DesignerMode.Trim(), out var parsedMode) ? parsedMode : TemplateMode.Add;
        template.RequiredTables = SplitCsv(DesignerRequiredTables);
        template.MainTable = DesignerMainTable.Trim();
        template.MainIdField = string.IsNullOrWhiteSpace(DesignerMainIdField) ? "ID" : DesignerMainIdField.Trim();
        template.Operations = DesignerOperations.ToList();
        template.ExcelMappings = DesignerExcelMappings.ToList();
        template.Relations = DesignerRelations.ToList();
        template.IdRules = DesignerIdRules.ToList();
        template.FormulaRules = DesignerFormulaRules.ToList();
        MergeDesignerDefaultsAndLocks();
        template.DefaultValues = DesignerDefaultValues
            .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
            .GroupBy(v => v.TableKey)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(v => v.FieldName, v => v.Value ?? string.Empty, StringComparer.Ordinal),
                StringComparer.Ordinal);
        template.LockedFields = DesignerLockedFields
            .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
            .GroupBy(v => v.TableKey)
            .ToDictionary(
                g => g.Key,
                g => g.Select(v => v.FieldName).Distinct(StringComparer.Ordinal).ToList(),
                StringComparer.Ordinal);
        template.PatchOptions = new PatchTemplateOptions
        {
            MarkerFormat = PatchMarkerFormat,
            UseMarkerFirst = true,
            FallbackToLineRange = PatchAllowLineRangeFallback,
            AllowAppendRows = PatchAllowAppendRows,
            AllowDeleteRows = PatchAllowDeleteRows,
            AllowRenameNode = PatchAllowRenameNode
        };

        AddTemplate(template);
        TemplateJsonText = _templateJson.Serialize(template);
        RefreshManualInputs(template);
        RefreshReferencePreview();
        NotifyModeProperties();
    }

    private void RemoveTemplate(string templateId)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            return;

        _templates.Remove(templateId);
        _templateFilePaths.Remove(templateId);
        var display = Templates.FirstOrDefault(t => string.Equals(t.TemplateId, templateId, StringComparison.OrdinalIgnoreCase));
        if (display is not null)
            Templates.Remove(display);
    }

    private void SaveTemplateToUserFolder(TaskTemplate template)
    {
        var folder = GetUserTemplateFolder();
        var path = Path.Combine(folder, $"{SanitizeFileName(template.TemplateId)}.json");
        _templateJson.Save(template, path);
        _templateFilePaths[template.TemplateId] = path;
        Log($"模板已自动保存：{path}");
    }

    private void DeleteUserTemplateFile(string templateId, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        var userFolder = Path.GetFullPath(GetUserTemplateFolder());
        var fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(userFolder, StringComparison.OrdinalIgnoreCase))
        {
            Log($"模板 {templateId} 来自内置或外部文件，仅从当前列表移除。");
            return;
        }

        File.Delete(fullPath);
        Log($"已删除用户模板文件：{fullPath}");
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }

    private void SelectFirstTemplateByMode(TemplateMode mode)
    {
        var template = _templates.Values.FirstOrDefault(t => t.Mode == mode);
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

    public IReadOnlyList<string> GetTableKeys() =>
        _tables.Keys.OrderBy(k => k).ToList();

    public IReadOnlyList<string> GetHeadersForTable(string tableKey)
    {
        if (string.IsNullOrWhiteSpace(tableKey) || !_tables.TryGetValue(tableKey, out var table))
            return Array.Empty<string>();

        return table.Headers.Where(h => !string.IsNullOrWhiteSpace(h)).ToList();
    }

    public string GetRowNodeNameForTable(string tableKey) =>
        _tables.TryGetValue(tableKey, out var table) ? table.RowNodeName : string.Empty;

    public void AddExcelMappingFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerExcelMappings, fields,
            field => new ExcelMapping { ExcelColumn = field, InputKey = field, TargetTable = tableKey, TargetField = field },
            (v, field) => string.Equals(v.TargetTable, tableKey, StringComparison.Ordinal) && string.Equals(v.TargetField, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"Excel 映射没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加 Excel 映射：{tableKey} +{added} 个字段。");
    }

    public void AddIdRuleFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerIdRules, fields,
            field => new IdRule { TableKey = tableKey, FieldName = field, Mode = "AutoIncrement", Step = 1 },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"ID 规则没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加 ID 规则：{tableKey} +{added} 个字段。");
    }

    public void AddOperationFromFields(string tableKey, IEnumerable<string> idFields, IEnumerable<string> loopFields, string operationType, string? patchNameInputKey)
    {
        if (string.IsNullOrWhiteSpace(tableKey))
        {
            Log("添加操作失败：没有选择表。");
            return;
        }

        var ids = idFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0)
        {
            Log("添加操作失败：没有选择 ID 字段。");
            return;
        }

        var loops = loopFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal).ToList();
        foreach (var idField in ids)
        {
            var loopField = loops.Count == 0 ? null : loops[Math.Min(ids.IndexOf(idField), loops.Count - 1)];
            var resolvedOpType = string.IsNullOrWhiteSpace(operationType)
                ? (CurrentMode == TemplateMode.Modify ? OperationType.Modify : OperationType.Add)
                : (Enum.TryParse<OperationType>(operationType, out var opType) ? opType : OperationType.Add);
            DesignerOperations.Add(new TableOperationRule
            {
                OperationId = $"op_{DesignerOperations.Count + 1}",
                OperationType = resolvedOpType,
                TableKey = tableKey,
                RowNodeName = GetRowNodeNameForTable(tableKey),
                IdField = idField,
                LoopField = loopField,
                LoopStartInputKey = WellKnownInputKeys.RewardStart,
                LoopEndInputKey = WellKnownInputKeys.RewardEnd,
                PatchNameInputKey = string.IsNullOrWhiteSpace(patchNameInputKey) ? null : patchNameInputKey
            });
        }

        Log($"已添加多表操作：{tableKey} +{ids.Count} 个 ID 字段。");
    }

    public void AddRelations(string sourceTable, string sourceField, string targetTable, IEnumerable<string> targetFields, string ruleType, decimal multiplier)
    {
        var added = 0;
        foreach (var targetField in targetFields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal))
        {
            if (DesignerRelations.Any(v =>
                    string.Equals(v.SourceTable, sourceTable, StringComparison.Ordinal) &&
                    string.Equals(v.SourceField, sourceField, StringComparison.Ordinal) &&
                    string.Equals(v.TargetTable, targetTable, StringComparison.Ordinal) &&
                    string.Equals(v.TargetField, targetField, StringComparison.Ordinal)))
                continue;

            DesignerRelations.Add(new RelationRule
            {
                SourceTable = sourceTable,
                SourceField = sourceField,
                TargetTable = targetTable,
                TargetField = targetField,
                RuleType = string.IsNullOrWhiteSpace(ruleType) || !Enum.TryParse<RuleType>(ruleType, out var rt) ? RuleType.Copy : rt,
                Multiplier = multiplier
            });
            added++;
        }

        Log(added == 0
            ? "关系规则没有新增：选择的源字段和目标字段关系已存在。"
            : $"已添加关系规则：{sourceTable}.{sourceField} -> {targetTable} +{added} 个字段。");
    }

    public void AddDefaultValueFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerDefaultValues, fields,
            field => new TemplateDefaultValueRow { TableKey = tableKey, FieldName = field, Value = GetManualInputReferenceValue(tableKey, field) },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        AddDistinctFields(
            DesignerLockedFields, fields,
            field => new LockedFieldRow { TableKey = tableKey, FieldName = field },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"默认值字段没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加默认值字段：{tableKey} +{added} 个。");
    }

    public void AddLockedFields(string tableKey, IEnumerable<string> fields)
    {
        var added = AddDistinctFields(
            DesignerLockedFields, fields,
            field => new LockedFieldRow { TableKey = tableKey, FieldName = field },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        AddDistinctFields(
            DesignerDefaultValues, fields,
            field => new TemplateDefaultValueRow { TableKey = tableKey, FieldName = field, Value = GetManualInputReferenceValue(tableKey, field) },
            (v, field) => string.Equals(v.TableKey, tableKey, StringComparison.Ordinal) && string.Equals(v.FieldName, field, StringComparison.Ordinal));
        Log(added == 0
            ? $"锁定字段没有新增：{tableKey} 中选择的字段已存在。"
            : $"已添加锁定字段：{tableKey} +{added} 个。");
    }

    public string BuildAddedRowsText()
    {
        var builder = new StringBuilder();
        foreach (var group in AddedRows.GroupBy(r => r.SourceTableKey))
        {
            var headers = _tables.TryGetValue(group.Key, out var table)
                ? table.Headers
                : group.SelectMany(r => r.Fields.Keys).Distinct(StringComparer.Ordinal).ToList();
            foreach (var row in group)
                builder.AppendLine(_writer.BuildElementLine(row, headers));
        }

        return builder.ToString().TrimEnd();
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

            AddTableView(PreviewTableViews, table.TableKey, table.Headers.ToList(), table.PreviewRows);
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
            AddTableView(AddedTableViews, group.Key, table?.Headers.ToList() ?? columns, group.ToList());
        }
    }

    private void RefreshReferencePreview()
    {
        var template = GetSelectedTemplate();
        if (template is null)
        {
            ReferencePreviewText = "请选择模板。";
            return;
        }

        var tableKeys = template.Operations.Select(o => o.TableKey)
            .Concat(template.RequiredTables)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (tableKeys.Count == 0)
        {
            ReferencePreviewText = "当前模板没有配置参与表。";
            return;
        }

        var builder = new StringBuilder();
        foreach (var tableKey in tableKeys)
        {
            if (!_tables.TryGetValue(tableKey, out var table))
            {
                builder.AppendLine($"[{tableKey}] 未导入 XML，暂无参考样例。");
                continue;
            }

            var row = table.PreviewRows.LastOrDefault();
            if (row is null)
            {
                builder.AppendLine($"[{tableKey}] 没有抽样行。");
                continue;
            }

            builder.AppendLine($"[{tableKey}] 参考样例（导入抽样中的最后一行）");
            builder.AppendLine(_writer.BuildElementLine(row, table.Headers));
            builder.AppendLine();
        }

        ReferencePreviewText = builder.ToString().Trim();
    }

    private static void AddTableView(ObservableCollection<TableRowsDisplay> target, string tableKey, IEnumerable<string> preferredColumns, IEnumerable<XmlRow> rows)
    {
        var rowList = rows.ToList();
        var view = new TableRowsDisplay
        {
            TableKey = tableKey,
            Title = $"{tableKey} ({rowList.Count} 行)"
        };

        var columns = preferredColumns.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).ToList();
        foreach (var extra in rowList.SelectMany(r => r.Fields.Keys).Where(c => !columns.Contains(c, StringComparer.Ordinal)))
            columns.Add(extra);

        foreach (var column in columns)
            view.Columns.Add(column);
        foreach (var row in rowList)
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

    private void ApplyUserInputsToTasks()
    {
        foreach (var task in Tasks)
            MergeUserInputs(task.Inputs);
    }

    private Dictionary<string, string> BuildUserInputs()
    {
        var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        MergeUserInputs(inputs);
        foreach (var row in ManualInputs)
        {
            var key = string.IsNullOrWhiteSpace(row.InputKey) ? row.ExcelColumn : row.InputKey;
            if (!string.IsNullOrWhiteSpace(key))
                inputs[key] = row.Value ?? string.Empty;
        }
        return inputs;
    }

    private void MergeUserInputs(Dictionary<string, string> inputs)
    {
        if (!string.IsNullOrWhiteSpace(ActivityName))
        {
            inputs[WellKnownInputKeys.ActivityName] = ActivityName.Trim();
            inputs["活动名称"] = ActivityName.Trim();
            inputs[WellKnownInputKeys.PatchName] = ActivityName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(RewardRange))
        {
            inputs[WellKnownInputKeys.RewardRange] = RewardRange.Trim();
            if (TryParseRewardRange(RewardRange, out var start, out var end))
            {
                inputs[WellKnownInputKeys.RewardStart] = start.ToString();
                inputs[WellKnownInputKeys.RewardEnd] = end.ToString();
            }
        }
    }

    private void EnsureManualTaskForPreview()
    {
        if (Tasks.Count > 0)
            return;

        if (ManualInputs.Count == 0 && string.IsNullOrWhiteSpace(ActivityName) && string.IsNullOrWhiteSpace(RewardRange))
            return;

        AddManualTask();
    }

    private void RefreshManualInputs(TaskTemplate template)
    {
        var oldValues = ManualInputs.ToDictionary(i => i.InputKey, i => i.Value, StringComparer.OrdinalIgnoreCase);
        ManualInputs.Clear();

        foreach (var mapping in template.ExcelMappings
                     .Where(m => !string.IsNullOrWhiteSpace(m.InputKey) || !string.IsNullOrWhiteSpace(m.ExcelColumn))
                     .GroupBy(m => string.IsNullOrWhiteSpace(m.InputKey) ? m.ExcelColumn : m.InputKey, StringComparer.OrdinalIgnoreCase)
                     .Select(g => g.First()))
        {
            var key = string.IsNullOrWhiteSpace(mapping.InputKey) ? mapping.ExcelColumn : mapping.InputKey;
            ManualInputs.Add(new ManualInputRow
            {
                InputKey = key,
                ExcelColumn = mapping.ExcelColumn,
                TargetTable = mapping.TargetTable,
                TargetField = mapping.TargetField,
                ReferenceValue = GetManualInputReferenceValue(mapping.TargetTable, mapping.TargetField),
                Required = mapping.Required,
                Value = oldValues.GetValueOrDefault(key, string.Empty)
            });
        }
    }

    private void RefreshManualInputSamples()
    {
        if (ManualInputs.Count == 0)
            return;

        var rows = ManualInputs.Select(input => new ManualInputRow
        {
            InputKey = input.InputKey,
            ExcelColumn = input.ExcelColumn,
            TargetTable = input.TargetTable,
            TargetField = input.TargetField,
            ReferenceValue = GetManualInputReferenceValue(input.TargetTable, input.TargetField),
            Required = input.Required,
            Value = input.Value
        }).ToList();

        ManualInputs.ReplaceWith(rows);
    }

    private string GetManualInputReferenceValue(string tableKey, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(tableKey) ||
            string.IsNullOrWhiteSpace(fieldName) ||
            !_tables.TryGetValue(tableKey, out var table))
        {
            return string.Empty;
        }

        var sampleRow = table.PreviewRows.LastOrDefault();
        if (sampleRow is null)
            return string.Empty;

        return sampleRow.Fields.GetValueOrDefault(fieldName, string.Empty);
    }

    private void LogTaskMessages(GenerationTask task, IEnumerable<ValidationMessage> messages)
    {
        foreach (var message in messages)
        {
            var location = string.Join(".", new[] { message.TableKey, message.FieldName }.Where(v => !string.IsNullOrWhiteSpace(v)));
            var suffix = string.IsNullOrWhiteSpace(location) ? string.Empty : $" [{location}]";
            Log($"{message.Level} 任务#{task.Sequence} {task.TemplateName}{suffix}: {message.Message}");
        }

        if (!string.IsNullOrWhiteSpace(task.Error) && !messages.Any(m => m.Level == "Error"))
            Log($"Error 任务#{task.Sequence} {task.TemplateName}: {task.Error}");
    }

    private void ResequenceTasks()
    {
        for (var i = 0; i < Tasks.Count; i++)
            Tasks[i].Sequence = i + 1;
    }

    private void NotifyModeProperties()
    {
        OnPropertyChanged(nameof(CurrentMode));
        OnPropertyChanged(nameof(CurrentModeText));
        OnPropertyChanged(nameof(CurrentModeHelp));
        OnPropertyChanged(nameof(ModeCycleButtonText));
    }

    private static bool TryParseRewardRange(string raw, out int start, out int end)
    {
        start = 0;
        end = 0;
        var parts = raw.Replace('～', '~').Replace('-', '~').Split('~', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out start) || !int.TryParse(parts[1], out end))
            return false;
        return true;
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
        Mode = TemplateMode.Add
    };

    private static int AddDistinctFields<T>(
        ObservableCollection<T> collection,
        IEnumerable<string> fields,
        Func<string, T> factory,
        Func<T, string, bool> isDuplicate)
    {
        var added = 0;
        foreach (var field in fields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal))
        {
            if (collection.Any(v => isDuplicate(v, field)))
                continue;
            collection.Add(factory(field));
            added++;
        }
        return added;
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
