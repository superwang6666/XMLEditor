using System.IO;
using System.Text;
using System.Text.Json;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel
{
    private void LoadDefaultConfig()
    {
        var baseDir = AppContext.BaseDirectory;
        _settings = LoadAppSettings(Path.Combine(baseDir, "appsettings.json"));
        _constants = LoadConstantsConfig(Path.Combine(baseDir, "constants.json"));
        XmlRootFolder = ResolveConfiguredXmlRoot(_settings.XmlRootFolder, baseDir);
        _tableDetect = TableDetectService.FromJsonFile(Path.Combine(baseDir, "table_detect_rules.json"));

        // 批量加载模板时 SelectedTemplateId setter 会触发 XML 加载的副作用，用此标志压制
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

    private static ConstantsConfig LoadConstantsConfig(string path)
    {
        if (!File.Exists(path))
            return new ConstantsConfig();

        try
        {
            return JsonSerializer.Deserialize<ConstantsConfig>(
                File.ReadAllText(path, Encoding.UTF8),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new ConstantsConfig();
        }
        catch
        {
            return new ConstantsConfig();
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
        RefreshManualInputs(template);

        DesignerFieldDefaults.ReplaceWith(template.FieldDefaults);

        PatchOptions.LoadFrom(template.PatchOptions);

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
        DesignerFieldDefaults.Clear();
        ManualInputs.Clear();
        PatchOptions.Reset();
        TemplateJsonText = string.Empty;
        ReferencePreviewText = "请选择模板。";
        NotifyModeProperties();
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
        template.FieldDefaults = DesignerFieldDefaults
            .Where(v => !string.IsNullOrWhiteSpace(v.TableKey) && !string.IsNullOrWhiteSpace(v.FieldName))
            .ToList();
        template.PatchOptions = PatchOptions.ToModel();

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
}
