using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class RuleEngineTests
{
    [Fact]
    public void Reward_range_inputs_drive_loop_generation()
    {
        var template = new TaskTemplate
        {
            Operations =
            [
                new TableOperationRule
                {
                    TableKey = "goods",
                    RowNodeName = "Item",
                    IdField = "ID",
                    LoopField = "RewardID",
                    LoopStartInputKey = "rewardStart",
                    LoopEndInputKey = "rewardEnd"
                }
            ]
        };
        var task = new GenerationTask
        {
            Template = template,
            Inputs = new() { ["rewardStart"] = "1000", ["rewardEnd"] = "1002" }
        };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "RewardID"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };

        var rows = new RuleEngine().PreviewAddRows(task, new Dictionary<string, XmlTable> { ["goods"] = table });

        Assert.Equal(["1000", "1001", "1002"], rows.Select(r => r.Get("RewardID")).ToArray());
    }

    [Fact]
    public void Locked_fields_keep_default_value()
    {
        var template = new TaskTemplate
        {
            Operations = [new TableOperationRule { TableKey = "goods", RowNodeName = "Item", IdField = "ID" }],
            DefaultValues = new(StringComparer.Ordinal) { ["goods"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["Type"] = "Locked" } },
            LockedFields = new(StringComparer.Ordinal) { ["goods"] = ["Type"] },
            ExcelMappings = [new ExcelMapping { InputKey = "type", TargetTable = "goods", TargetField = "Type" }]
        };
        var task = new GenerationTask { Template = template, Inputs = new() { ["type"] = "ExcelValue" } };
        var table = new XmlTable { TableKey = "goods", RowNodeName = "Item", Headers = ["ID", "Type"], MaxIdsByField = { ["ID"] = 9 }, UniqueIndexes = { ["ID"] = [] } };

        var rows = new RuleEngine().PreviewAddRows(task, new Dictionary<string, XmlTable> { ["goods"] = table });

        Assert.Equal("Locked", rows[0].Get("Type"));
    }
}
