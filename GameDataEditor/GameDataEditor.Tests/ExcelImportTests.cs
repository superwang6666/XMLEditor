using ClosedXML.Excel;
using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class ExcelImportTests
{
    [Fact]
    public void Imports_single_template_tasks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("tasks");
            sheet.Cell(1, 1).Value = "taskName";
            sheet.Cell(1, 2).Value = "titleZh";
            sheet.Cell(2, 1).Value = "任务A";
            sheet.Cell(2, 2).Value = "黑暗";
            workbook.SaveAs(path);
        }

        var template = new TaskTemplate { TemplateId = "title", TemplateName = "称号模板" };
        var tasks = new ExcelImportService().Import(path, new Dictionary<string, TaskTemplate> { ["title"] = template }, "title");

        Assert.Single(tasks);
        Assert.Equal("任务A", tasks[0].TaskName);
        Assert.Equal("黑暗", tasks[0].Inputs["titleZh"]);
    }

    [Fact]
    public void Imports_mixed_template_tasks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("tasks");
            sheet.Cell(1, 1).Value = "template";
            sheet.Cell(1, 2).Value = "taskName";
            sheet.Cell(2, 1).Value = "title";
            sheet.Cell(2, 2).Value = "任务A";
            workbook.SaveAs(path);
        }

        var template = new TaskTemplate { TemplateId = "title", TemplateName = "称号模板" };
        var tasks = new ExcelImportService().Import(path, new Dictionary<string, TaskTemplate> { ["title"] = template });

        Assert.Single(tasks);
        Assert.Equal("title", tasks[0].TemplateId);
    }

    [Fact]
    public void Imports_mixed_template_tasks_from_chinese_template_column()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("tasks");
            sheet.Cell(1, 1).Value = "模板";
            sheet.Cell(1, 2).Value = "taskName";
            sheet.Cell(2, 1).Value = "activity_reward_patch";
            sheet.Cell(2, 2).Value = "任务B";
            workbook.SaveAs(path);
        }

        var template = new TaskTemplate { TemplateId = "activity_reward_patch", TemplateName = "Patch模板" };
        var tasks = new ExcelImportService().Import(path, new Dictionary<string, TaskTemplate> { ["activity_reward_patch"] = template });

        Assert.Single(tasks);
        Assert.Equal("activity_reward_patch", tasks[0].TemplateId);
    }
}
