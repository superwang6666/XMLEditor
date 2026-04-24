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
    public ObservableCollection<XmlRowDisplay> PreviewRows { get; } = new();
    public ObservableCollection<XmlRowDisplay> AddedRows { get; } = new();
    public ObservableCollection<GenerationTask> Tasks { get; } = new();
    public ObservableCollection<TemplateDisplay> Templates { get; } = new();
    public ObservableCollection<string> Logs { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentMode))]
    [NotifyPropertyChangedFor(nameof(CurrentModeText))]
    [NotifyPropertyChangedFor(nameof(CurrentModeHelp))]
    private string selectedTemplateId = "title";

    [ObservableProperty]
    private string templateJsonText = string.Empty;

    [ObservableProperty]
    private string patchPreviewText = string.Empty;

    [ObservableProperty]
    private string statusText = "Ready";

    public string CurrentMode => GetSelectedTemplate()?.Mode ?? "Add";

    public string CurrentModeText => CurrentMode switch
    {
        "Modify" => "更改模式 / Patch",
        "Mixed" => "混合模式",
        _ => "新增模式"
    };

    public string CurrentModeHelp => CurrentMode switch
    {
        "Modify" => "导入活动/配置 XML 和 Patch Excel 后，预览会生成 Patch 片段。",
        "Mixed" => "同一个任务可以同时生成新增行和 Patch 片段。",
        _ => "导入 goods/outfit/outfitstar 和 Excel 后，预览会生成新增 XML 行。"
    };

    partial void OnSelectedTemplateIdChanged(string value)
    {
        if (GetSelectedTemplate() is { } template)
            TemplateJsonText = _templateJson.Serialize(template);
    }

    public MainViewModel()
    {
        LoadDefaultConfig();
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
    private void ImportExcel()
    {
        var dialog = new OpenFileDialog { Filter = "Excel files|*.xlsx;*.xlsm|All files|*.*" };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            var tasks = _excelImport.Import(dialog.FileName, _templates, SelectedTemplateId);
            Tasks.Clear();
            foreach (var task in tasks)
                Tasks.Add(task);
            Log($"已导入 Excel 任务：{tasks.Count} 条，当前模式：{CurrentModeText}");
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
        PatchPreviewText = string.Empty;

        foreach (var task in Tasks)
        {
            _executor.Preview(task, _tables);
            foreach (var row in task.PreviewAddedRows)
                AddedRows.Add(XmlRowDisplay.FromRow(row));
            AppendPatchPreview(task.PreviewPatchFragments);
        }

        Log($"预览完成：新增 {AddedRows.Count} 行，Patch {Tasks.Sum(t => t.PreviewPatchFragments.Count)} 个。");
    }

    [RelayCommand]
    private void ExecuteTasks()
    {
        AddedRows.Clear();
        PatchPreviewText = string.Empty;
        var ok = _executor.Execute(Tasks, _tables, Log);
        foreach (var row in _tables.Values.SelectMany(t => t.AddedRows))
            AddedRows.Add(XmlRowDisplay.FromRow(row));
        foreach (var fragment in _tables.Values.SelectMany(t => t.PatchFragments))
            AppendPatchPreview(new[] { fragment });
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
                RefreshPreviewRows();
                Log($"已加载 {table.FileName}：{table.RowCount} 行，识别为 {table.TableKey}");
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
        TemplateJsonText = _templateJson.Serialize(template);
    }

    private void SelectFirstTemplateByMode(string mode)
    {
        var template = _templates.Values.FirstOrDefault(t => string.Equals(t.Mode, mode, StringComparison.OrdinalIgnoreCase));
        if (template is null)
        {
            Log($"没有找到 {mode} 模式模板。可以导入模板 JSON 或在右侧修改当前模板 Mode。");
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

    private void RefreshPreviewRows()
    {
        PreviewRows.Clear();
        foreach (var row in _tables.Values.SelectMany(t => t.PreviewRows))
            PreviewRows.Add(XmlRowDisplay.FromRow(row));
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

    private static TaskTemplate CreateFallbackTemplate() => new()
    {
        TemplateId = "empty",
        TemplateName = "空模板",
        Mode = "Add"
    };
}
