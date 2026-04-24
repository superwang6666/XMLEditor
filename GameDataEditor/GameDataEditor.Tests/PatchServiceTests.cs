using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class PatchServiceTests
{
    [Fact]
    public void Locates_patch_by_marker()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 活动_奖励 -->", "<Activity ID=\"1\" Reward=\"A\"/>", "<!-- END_PATCH 活动_奖励 -->"]);

        var rows = new PatchService().LocateRows(path, "活动_奖励", null, null);

        Assert.Single(rows);
        Assert.Equal("1", rows[0].Get("ID"));
    }

    [Fact]
    public void Builds_patch_with_modified_fields()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<Activity ID=\"1\" Reward=\"A\"/>"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var template = new TaskTemplate
        {
            ExcelMappings = [new ExcelMapping { InputKey = "reward", TargetTable = "activity", TargetField = "Reward" }]
        };
        var task = new GenerationTask { Template = template, Inputs = new() { ["activityName"] = "活动", ["moduleName"] = "奖励", ["startLine"] = "1", ["endLine"] = "1", ["reward"] = "B" } };
        var op = new TableOperationRule { TableKey = "activity", PatchNameInputKey = "activityName", PatchModuleInputKey = "moduleName", StartLineInputKey = "startLine", EndLineInputKey = "endLine" };

        var fragment = new PatchService().BuildPatchFragment(table, task, op);

        Assert.Equal("活动_奖励", fragment.PatchName);
        Assert.Equal("B", fragment.Rows[0].Get("Reward"));
    }

    [Fact]
    public void Detects_unbalanced_patch_markers()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 活动_奖励 -->", "<Activity ID=\"1\" Reward=\"A\"/>"]);

        var ok = new PatchService().HasBalancedPatchMarkers(path, out var error);

        Assert.False(ok);
        Assert.Contains("END_PATCH", error);
    }
}
