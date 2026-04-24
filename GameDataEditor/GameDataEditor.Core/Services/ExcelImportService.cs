using ClosedXML.Excel;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class ExcelImportService
{
    private static readonly string[] MixedTemplateColumns = ["template", "模板", "类型", "taskType"];

    public List<GenerationTask> Import(
        string path,
        IReadOnlyDictionary<string, TaskTemplate> templates,
        string? selectedTemplateId = null,
        string templateColumn = "template")
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();
        var headerRow = sheet.FirstRowUsed() ?? throw new InvalidOperationException("Excel 没有表头。");
        var headers = headerRow.CellsUsed().ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());
        var tasks = new List<GenerationTask>();
        var sequence = 1;

        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (col, name) in headers)
            {
                if (!string.IsNullOrWhiteSpace(name))
                    inputs[name] = row.Cell(col).GetFormattedString();
            }

            if (inputs.Values.All(string.IsNullOrWhiteSpace))
                continue;

            var templateId = ResolveTemplateId(inputs, selectedTemplateId, templateColumn);
            if (!templates.TryGetValue(templateId, out var template))
                throw new InvalidOperationException($"找不到模板：{templateId}");

            tasks.Add(new GenerationTask
            {
                Sequence = sequence++,
                TemplateId = template.TemplateId,
                Template = template,
                TaskName = inputs.GetValueOrDefault("taskName", inputs.GetValueOrDefault("任务名", $"{template.TemplateName}-{sequence - 1}")),
                Inputs = inputs
            });
        }

        return tasks;
    }

    private static string ResolveTemplateId(Dictionary<string, string> inputs, string? selectedTemplateId, string templateColumn)
    {
        if (!string.IsNullOrWhiteSpace(selectedTemplateId))
            return selectedTemplateId;

        foreach (var key in new[] { templateColumn }.Concat(MixedTemplateColumns).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (inputs.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        throw new InvalidOperationException("混合模板模式需要 Excel 包含 template / 模板 / 类型 / taskType 列。");
    }
}
