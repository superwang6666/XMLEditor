using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class TaskQueueTests
{
    [Fact]
    public void Executes_add_task()
    {
        var template = new TaskTemplate
        {
            TemplateId = "simple",
            RequiredTables = ["goods"],
            Operations = [new TableOperationRule { TableKey = "goods", RowNodeName = "Item", IdField = "ID" }],
            ExcelMappings = [new ExcelMapping { InputKey = "name", TargetTable = "goods", TargetField = "Name", Required = true }]
        };
        var task = new GenerationTask { Sequence = 1, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "A" } };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "Name"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };
        var tables = new Dictionary<string, XmlTable> { ["goods"] = table };

        var ok = new TaskQueueExecutor().Execute([task], tables);

        Assert.True(ok);
        Assert.Single(table.AddedRows);
        Assert.Equal("10", table.AddedRows[0].Get("ID"));
        Assert.Equal("A", table.AddedRows[0].Get("Name"));
    }

    [Fact]
    public void Stops_queue_transactionally_when_later_task_fails()
    {
        var template = new TaskTemplate
        {
            TemplateId = "simple",
            RequiredTables = ["goods"],
            Operations = [new TableOperationRule { TableKey = "goods", RowNodeName = "Item", IdField = "ID" }],
            ExcelMappings = [new ExcelMapping { InputKey = "name", TargetTable = "goods", TargetField = "Name", Required = true }]
        };
        var okTask = new GenerationTask { Sequence = 1, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "A" } };
        var failedTask = new GenerationTask { Sequence = 2, Template = template, TemplateId = "simple", Inputs = new() };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "Name"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };
        var tables = new Dictionary<string, XmlTable> { ["goods"] = table };

        var ok = new TaskQueueExecutor().Execute([okTask, failedTask], tables);

        Assert.False(ok);
        Assert.Empty(table.AddedRows);
    }

    [Fact]
    public void Cross_task_id_uniqueness_is_maintained()
    {
        var template = new TaskTemplate
        {
            TemplateId = "simple",
            RequiredTables = ["goods"],
            Operations = [new TableOperationRule { TableKey = "goods", RowNodeName = "Item", IdField = "ID" }],
            ExcelMappings = [new ExcelMapping { InputKey = "name", TargetTable = "goods", TargetField = "Name", Required = true }]
        };
        var first = new GenerationTask { Sequence = 1, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "A" } };
        var second = new GenerationTask { Sequence = 2, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "B" } };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "Name"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };
        var tables = new Dictionary<string, XmlTable> { ["goods"] = table };

        var ok = new TaskQueueExecutor().Execute([first, second], tables);

        Assert.True(ok);
        Assert.Equal(["10", "11"], table.AddedRows.Select(r => r.Get("ID")).ToList());
    }

    [Fact]
    public void Preview_queue_uses_prior_task_rows_for_later_ids()
    {
        var template = new TaskTemplate
        {
            TemplateId = "simple",
            RequiredTables = ["goods"],
            Operations = [new TableOperationRule { TableKey = "goods", RowNodeName = "Item", IdField = "ID" }],
            ExcelMappings = [new ExcelMapping { InputKey = "name", TargetTable = "goods", TargetField = "Name", Required = true }]
        };
        var first = new GenerationTask { Sequence = 1, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "A" } };
        var second = new GenerationTask { Sequence = 2, Template = template, TemplateId = "simple", Inputs = new() { ["name"] = "B" } };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "Name"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };
        var tables = new Dictionary<string, XmlTable> { ["goods"] = table };

        var ok = new TaskQueueExecutor().PreviewQueue([first, second], tables);

        Assert.True(ok);
        Assert.Equal("10", first.PreviewAddedRows[0].Get("ID"));
        Assert.Equal("11", second.PreviewAddedRows[0].Get("ID"));
        Assert.Empty(table.AddedRows);
    }
}
