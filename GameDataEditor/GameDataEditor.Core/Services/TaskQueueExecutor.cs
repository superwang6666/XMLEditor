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

    public List<ValidationMessage> Preview(GenerationTask task, Dictionary<string, XmlTable> tables)
    {
        task.Messages.Clear();
        task.PreviewAddedRows.Clear();
        task.PreviewPatchFragments.Clear();
        task.Error = string.Empty;

        var messages = _validationService.ValidateTask(task, tables);
        if (messages.Any(m => m.Level == "Error"))
        {
            task.Messages.AddRange(messages);
            task.Status = TaskStatus.Failed;
            task.Error = string.Join(Environment.NewLine, messages.Where(m => m.Level == "Error").Select(m => m.Message));
            return messages;
        }

        if (task.Template is null)
            return messages;

        var added = _ruleEngine.PreviewAddRows(task, tables);
        task.PreviewAddedRows.AddRange(added);
        messages.AddRange(_validationService.ValidateGeneratedRows(task, added, tables));

        foreach (var op in task.Template.Operations.Where(o => o.OperationType == "Modify"))
        {
            if (tables.TryGetValue(op.TableKey, out var table))
                task.PreviewPatchFragments.Add(_patchService.BuildPatchFragment(table, task, op));
        }

        task.Messages.AddRange(messages);
        task.Status = messages.Any(m => m.Level == "Error") ? TaskStatus.Failed : TaskStatus.Previewed;
        if (task.Status == TaskStatus.Failed)
            task.Error = string.Join(Environment.NewLine, messages.Where(m => m.Level == "Error").Select(m => m.Message));
        return messages;
    }

    public bool Execute(IEnumerable<GenerationTask> tasks, Dictionary<string, XmlTable> tables, Action<string>? log = null)
    {
        foreach (var task in tasks.OrderBy(t => t.Sequence))
        {
            task.Status = TaskStatus.Running;
            log?.Invoke($"执行任务 {task.Sequence}: {task.TaskName}");
            var messages = Preview(task, tables);
            if (messages.Any(m => m.Level == "Error"))
            {
                log?.Invoke($"任务失败：{task.Error}");
                task.Status = TaskStatus.Failed;
                return false;
            }

            foreach (var row in task.PreviewAddedRows)
            {
                if (tables.TryGetValue(row.SourceTableKey, out var table))
                {
                    table.AddedRows.Add(row);
                    foreach (var (field, index) in table.UniqueIndexes)
                    {
                        var value = row.Get(field);
                        if (!string.IsNullOrWhiteSpace(value))
                            index.Add(value);
                    }
                }
            }

            foreach (var fragment in task.PreviewPatchFragments)
            {
                if (tables.TryGetValue(fragment.TableKey, out var table))
                    table.PatchFragments.Add(fragment);
            }

            task.Status = TaskStatus.Completed;
        }

        return true;
    }
}
