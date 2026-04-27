using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;
using TaskStatus = GameDataEditor.Core.Enums.TaskStatus;

namespace GameDataEditor.Core.Services;

public class TaskQueueExecutor
{
    private readonly RuleEngine _ruleEngine;
    private readonly ValidationService _validationService;
    private readonly PatchService _patchService;

    public TaskQueueExecutor(RuleEngine? ruleEngine = null, ValidationService? validationService = null, PatchService? patchService = null)
    {
        _ruleEngine = ruleEngine ?? new RuleEngine();
        _validationService = validationService ?? new ValidationService();
        _patchService = patchService ?? new PatchService();
    }

    public List<ValidationMessage> Preview(GenerationTask task, Dictionary<string, XmlTable> tables, ConstantsConfig? constants = null)
    {
        task.Messages.Clear();
        task.PreviewAddedRows.Clear();
        task.PreviewPatchFragments.Clear();
        task.Error = string.Empty;

        try
        {
            var messages = _validationService.ValidateTask(task, tables);
            if (messages.Any(m => m.Level == "Error"))
                return FailPreview(task, messages);

            if (task.Template is null)
                return messages;

            var generated = _ruleEngine.PreviewAddRows(task, tables, constants);
            var visibleAdded = generated
                .Where(row => !IsAppendInPatchRow(task.Template, row))
                .ToList();
            task.PreviewAddedRows.AddRange(visibleAdded);
            messages.AddRange(_validationService.ValidateGeneratedRows(task, generated, tables));

            foreach (var op in task.Template.Operations.Where(o => o.OperationType == OperationType.Modify))
            {
                if (tables.TryGetValue(op.TableKey, out var table))
                    task.PreviewPatchFragments.Add(_patchService.BuildPatchFragment(table, task, op));
            }

            foreach (var op in task.Template.Operations.Where(o => o.OperationType == OperationType.Delete))
            {
                if (tables.TryGetValue(op.TableKey, out var table))
                    task.PreviewPatchFragments.Add(_patchService.BuildDeletePatchFragment(table, task, op));
            }

            foreach (var op in task.Template.Operations.Where(o => o.OperationType == OperationType.AppendInPatch))
            {
                if (!tables.TryGetValue(op.TableKey, out var table))
                    continue;

                var rows = generated.Where(r => r.SourceTableKey == op.TableKey).ToList();
                if (rows.Count > 0)
                    task.PreviewPatchFragments.Add(_patchService.BuildAppendPatchFragment(table, task, op, rows));
            }

            task.Messages.AddRange(messages);
            task.Status = messages.Any(m => m.Level == "Error") ? TaskStatus.Failed : TaskStatus.Previewed;
            if (task.Status == TaskStatus.Failed)
                task.Error = string.Join(Environment.NewLine, messages.Where(m => m.Level == "Error").Select(m => m.Message));
            return messages;
        }
        catch (Exception ex)
        {
            return FailPreview(task, new List<ValidationMessage>
            {
                new() { Level = "Error", Message = ex.Message, TaskId = task.TaskId }
            });
        }
    }

    public bool Execute(IEnumerable<GenerationTask> tasks, Dictionary<string, XmlTable> tables, Action<string>? log = null, ConstantsConfig? constants = null)
    {
        var orderedTasks = tasks.OrderBy(t => t.Sequence).ToList();
        var tempTables = CloneTables(tables);

        foreach (var task in orderedTasks)
        {
            task.Status = TaskStatus.Running;
            log?.Invoke($"预检任务 {task.Sequence}: {task.TaskName}");
            var messages = Preview(task, tempTables, constants);
            if (messages.Any(m => m.Level == "Error"))
            {
                log?.Invoke($"任务失败，队列未写入任何新数据：{task.Error}");
                task.Status = TaskStatus.Failed;
                return false;
            }

            StageTaskResult(task, tempTables, includePatchRowsInAddedRows: true);
        }

        foreach (var task in orderedTasks)
        {
            log?.Invoke($"写入任务结果 {task.Sequence}: {task.TaskName}");
            foreach (var row in task.PreviewAddedRows)
            {
                if (tables.TryGetValue(row.SourceTableKey, out var table))
                {
                    table.AddedRows.Add(row);
                    AddGeneratedRowToIndexes(table, row);
                }
            }

            foreach (var fragment in task.PreviewPatchFragments)
            {
                if (tables.TryGetValue(fragment.TableKey, out var table))
                {
                    table.PatchFragments.Add(fragment);
                    foreach (var row in fragment.Rows.Where(r => r.IsNew))
                        AddGeneratedRowToIndexes(table, row);
                }
            }

            task.Status = TaskStatus.Completed;
        }

        return true;
    }

    public bool PreviewQueue(IEnumerable<GenerationTask> tasks, Dictionary<string, XmlTable> tables, Action<string>? log = null, ConstantsConfig? constants = null)
    {
        var orderedTasks = tasks.OrderBy(t => t.Sequence).ToList();
        var tempTables = CloneTables(tables);

        foreach (var task in orderedTasks)
        {
            log?.Invoke($"预览任务 {task.Sequence}: {task.TaskName}");
            var messages = Preview(task, tempTables, constants);
            if (messages.Any(m => m.Level == "Error"))
            {
                log?.Invoke($"任务预览失败，后续任务未预览：{task.Error}");
                task.Status = TaskStatus.Failed;
                return false;
            }

            StageTaskResult(task, tempTables, includePatchRowsInAddedRows: true);
        }

        return true;
    }

    private static List<ValidationMessage> FailPreview(GenerationTask task, List<ValidationMessage> messages)
    {
        task.Messages.AddRange(messages);
        task.Status = TaskStatus.Failed;
        task.Error = string.Join(Environment.NewLine, messages.Where(m => m.Level == "Error").Select(m => m.Message));
        return messages;
    }

    private static bool IsAppendInPatchRow(TaskTemplate template, XmlRow row) =>
        template.Operations.Any(o => o.OperationType == OperationType.AppendInPatch && o.TableKey == row.SourceTableKey)
        && !template.Operations.Any(o => o.OperationType == OperationType.Add && o.TableKey == row.SourceTableKey);

    private static void StageTaskResult(GenerationTask task, Dictionary<string, XmlTable> tables, bool includePatchRowsInAddedRows)
    {
        foreach (var row in task.PreviewAddedRows)
        {
            if (!tables.TryGetValue(row.SourceTableKey, out var table))
                continue;

            table.AddedRows.Add(row);
            AddGeneratedRowToIndexes(table, row);
        }

        foreach (var fragment in task.PreviewPatchFragments)
        {
            if (!tables.TryGetValue(fragment.TableKey, out var table))
                continue;

            table.PatchFragments.Add(fragment);
            foreach (var row in fragment.Rows.Where(r => r.IsNew))
            {
                if (includePatchRowsInAddedRows)
                    table.AddedRows.Add(row);
                AddGeneratedRowToIndexes(table, row);
            }
        }
    }

    private static Dictionary<string, XmlTable> CloneTables(Dictionary<string, XmlTable> source)
    {
        return source.ToDictionary(
            p => p.Key,
            p =>
            {
                var table = p.Value;
                return new XmlTable
                {
                    TableKey = table.TableKey,
                    FilePath = table.FilePath,
                    FileName = table.FileName,
                    RowNodeName = table.RowNodeName,
                    Headers = table.Headers.ToList(),
                    PreviewRows = table.PreviewRows.ToList(),
                    AddedRows = table.AddedRows.ToList(),
                    PatchFragments = table.PatchFragments.ToList(),
                    RowCount = table.RowCount,
                    MaxIdsByField = new Dictionary<string, long>(table.MaxIdsByField, StringComparer.Ordinal),
                    UniqueIndexes = table.UniqueIndexes.ToDictionary(
                        i => i.Key,
                        i => new HashSet<string>(i.Value, StringComparer.Ordinal),
                        StringComparer.Ordinal)
                };
            },
            StringComparer.Ordinal);
    }

    private static void AddGeneratedRowToIndexes(XmlTable table, XmlRow row)
    {
        foreach (var (field, index) in table.UniqueIndexes)
        {
            var value = row.Get(field);
            if (!string.IsNullOrWhiteSpace(value))
                index.Add(value);
        }
    }
}
