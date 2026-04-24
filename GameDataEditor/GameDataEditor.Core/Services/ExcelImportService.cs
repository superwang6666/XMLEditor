using ClosedXML.Excel;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class ExcelImportService
{
    public List<GenerationTask> Import(string path, IReadOnlyDictionary<string, TaskTemplate> templates, string? selectedTemplateId = null, string templateColumn = "template")
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();
        var headerRow = sheet.FirstRowUsed() ?? throw new InvalidOperationException("Excel 没有表头。");
        var headers = headerRow.CellsUsed().ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());
        var rows = sheet.RowsUsed().Skip(1);
        var tasks = new List<GenerationTask>();
        var sequence = 1;

        foreach (var row in rows)
        {
            var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (col, name) in headers)
                inputs[name] = row.Cell(col).GetFormattedString();

            var templateId = selectedTemplateId;
            if (string.IsNullOrWhiteSpace(templateId))
            {
                templateId = inputs.TryGetValue(templateColumn, out var value) ? value : string.Empty;
                if (string.IsNullOrWhiteSpace(templateId))
                    templateId = inputs.TryGetValue("taskType", out var type) ? type : string.Empty;
            }

            if (!templates.TryGetValue(templateId ?? string.Empty, out var template))
                throw new InvalidOperationException($"找不到模板：{templateId}");

            tasks.Add(new GenerationTask
            {
                Sequence = sequence++,
                TemplateId = template.TemplateId,
                Template = template,
                TaskName = inputs.GetValueOrDefault("taskName", $"{template.TemplateName}-{sequence - 1}"),
                Inputs = inputs
            });
        }

        return tasks;
    }
}
