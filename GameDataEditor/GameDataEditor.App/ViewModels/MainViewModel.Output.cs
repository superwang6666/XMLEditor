using System.Collections.ObjectModel;
using System.Text;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel
{
    public string BuildAddedRowsText()
    {
        var builder = new StringBuilder();
        foreach (var group in Added.Rows.GroupBy(r => r.SourceTableKey))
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
        Preview.Clear();

        var columns = new List<string>();
        foreach (var table in _tables.Values.OrderBy(t => t.TableKey))
        {
            foreach (var header in table.Headers)
            {
                if (!columns.Contains(header, StringComparer.Ordinal))
                    columns.Add(header);
            }

            foreach (var row in table.PreviewRows)
                Preview.Rows.Add(row);

            AddTableView(Preview.TableViews, table.TableKey, table.Headers.ToList(), table.PreviewRows);
        }

        foreach (var column in columns)
            Preview.Columns.Add(column);
    }

    private void RefreshAddedColumns()
    {
        Added.Columns.Clear();
        Added.TableViews.Clear();
        var columns = Added.Rows.SelectMany(r => r.Fields.Keys).Distinct(StringComparer.Ordinal).ToList();
        foreach (var column in columns)
            Added.Columns.Add(column);

        foreach (var group in Added.Rows.GroupBy(r => string.IsNullOrWhiteSpace(r.SourceTableKey) ? "(unknown)" : r.SourceTableKey).OrderBy(g => g.Key))
        {
            var table = _tables.GetValueOrDefault(group.Key);
            AddTableView(Added.TableViews, group.Key, table?.Headers.ToList() ?? columns, group.ToList());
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
            inputs[WellKnownInputKeys.ActivityName] = ActivityName.Trim();  // 模板 token {activityName}
            inputs[WellKnownInputKeys.PatchName] = ActivityName.Trim();    // patch 文件名前缀，沿用活动名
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
                Value = oldValues.GetValueOrDefault(key, string.Empty),
                Options = GetFieldOptions(mapping)
            });
        }
    }

    private void RefreshManualInputSamples()
    {
        var template = GetSelectedTemplate();
        foreach (var input in ManualInputs)
        {
            input.ReferenceValue = GetManualInputReferenceValue(input.TargetTable, input.TargetField);
            var mapping = template?.ExcelMappings.FirstOrDefault(m =>
                string.Equals(string.IsNullOrWhiteSpace(m.InputKey) ? m.ExcelColumn : m.InputKey,
                    input.InputKey, StringComparison.OrdinalIgnoreCase));
            input.Options = mapping is not null ? GetFieldOptions(mapping) : GetFieldOptions(input.TargetTable, input.TargetField);
        }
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

    private IReadOnlyList<string> GetFieldOptions(ExcelMapping mapping)
    {
        if (!string.IsNullOrWhiteSpace(mapping.FieldEnumName)
            && _constants.FieldEnums.TryGetValue(mapping.FieldEnumName, out var enumConfig))
            return enumConfig.Options.Select(o => o.Label).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        if (!string.IsNullOrWhiteSpace(mapping.TierTableKey)
            && _constants.TierTables.TryGetValue(mapping.TierTableKey, out var tierConfig))
            return tierConfig.Rows.Select(r => r.Tier).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();

        return GetFieldOptions(mapping.TargetTable, mapping.TargetField);
    }

    private IReadOnlyList<string> GetFieldOptions(string tableKey, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(tableKey) ||
            string.IsNullOrWhiteSpace(fieldName) ||
            !_tables.TryGetValue(tableKey, out var table) ||
            table.PreviewRows.Count < 2)
            return Array.Empty<string>();

        var distinct = table.PreviewRows
            .Select(r => r.Fields.GetValueOrDefault(fieldName, string.Empty))
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return distinct.Count is >= 2 and <= 15 ? distinct : Array.Empty<string>();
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
}
