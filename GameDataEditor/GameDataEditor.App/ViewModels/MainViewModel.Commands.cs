using System.IO;
using CommunityToolkit.Mvvm.Input;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;
using Microsoft.Win32;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel
{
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
    private void OpenUserTemplateFolder()
    {
        var folder = GetUserTemplateFolder();
        Directory.CreateDirectory(folder);
        System.Diagnostics.Process.Start("explorer.exe", folder);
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
        RuleType = RuleType.Formula,
        Expression = $"{{{DesignerMainTable}.{DesignerMainIdField}}}"
    });

    [RelayCommand]
    private void AddFieldDefault() => DesignerFieldDefaults.Add(new FieldDefaultRule
    {
        TableKey = DesignerMainTable,
        FieldName = "Field",
        Value = string.Empty,
        IsLocked = true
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
        Added.Clear();
        PatchPreviewText = string.Empty;

        if (Tasks.Count == 0)
        {
            Log("没有可预览的任务。请先快速填表并添加任务，或导入 Excel。");
            return;
        }

        _executor.PreviewQueue(Tasks, _tables, Log, _constants);
        foreach (var task in Tasks.OrderBy(t => t.Sequence))
        {
            LogTaskMessages(task, task.Messages);
            foreach (var row in task.PreviewAddedRows)
                Added.Rows.Add(row);
            AppendPatchPreview(task.PreviewPatchFragments);
        }

        RefreshAddedColumns();
        Log($"预览完成：新增 {Added.Rows.Count} 行，Patch {Tasks.Sum(t => t.PreviewPatchFragments.Count)} 个。");
        if (Added.Rows.Count == 0 && Tasks.All(t => t.PreviewPatchFragments.Count == 0))
            Log("预览没有生成任何行。请检查 XML 是否导入、模板参与表是否匹配、快速填表必填项是否完整。");
    }

    [RelayCommand]
    private void ExecuteTasks()
    {
        EnsureManualTaskForPreview();
        ApplyUserInputsToTasks();
        Added.Clear();
        PatchPreviewText = string.Empty;

        if (Tasks.Count == 0)
        {
            Log("没有可执行的任务。请先快速填表并添加任务，或导入 Excel。");
            return;
        }

        var ok = _executor.Execute(Tasks, _tables, Log, _constants);
        foreach (var task in Tasks)
            LogTaskMessages(task, task.Messages);
        foreach (var row in _tables.Values.SelectMany(t => t.AddedRows))
            Added.Rows.Add(row);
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
}
