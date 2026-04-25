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

        var rows = new PatchService().LocateRows(path, "活动_奖励");

        Assert.Single(rows);
        Assert.Equal("1", rows[0].Get("ID"));
    }

    [Fact]
    public void Builds_patch_with_modified_fields()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 活动_奖励 -->", "<Activity ID=\"1\" Reward=\"A\"/>", "<!-- END_PATCH 活动_奖励 -->"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var template = new TaskTemplate
        {
            ExcelMappings = [new ExcelMapping { InputKey = "reward", TargetTable = "activity", TargetField = "Reward" }]
        };
        var task = new GenerationTask { Template = template, Inputs = new() { ["activityName"] = "活动", ["moduleName"] = "奖励", ["reward"] = "B" } };
        var op = new TableOperationRule { TableKey = "activity", PatchNameInputKey = "activityName", PatchModuleInputKey = "moduleName" };

        var fragment = new PatchService().BuildPatchFragment(table, task, op);

        Assert.Equal("活动_奖励", fragment.PatchName);
        Assert.Equal("B", fragment.Rows[0].Get("Reward"));
    }

    [Fact]
    public void Requires_marker_or_line_range()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<Activity ID=\"1\" Reward=\"A\"/>"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var task = new GenerationTask { Template = new TaskTemplate(), Inputs = new() { ["activityName"] = "活动" } };
        var op = new TableOperationRule { TableKey = "activity", PatchNameInputKey = "activityName" };

        var ex = Assert.Throws<InvalidOperationException>(() => new PatchService().BuildPatchFragment(table, task, op));

        Assert.Contains("找不到 Patch 标签区块", ex.Message);
    }

    [Fact]
    public void Falls_back_to_line_range_when_no_marker_found()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<Activity ID=\"1\" Reward=\"A\"/>", "<Activity ID=\"2\" Reward=\"B\"/>"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var template = new TaskTemplate
        {
            PatchOptions = new PatchTemplateOptions { FallbackToLineRange = true },
            ExcelMappings = [new ExcelMapping { InputKey = "reward", TargetTable = "activity", TargetField = "Reward" }]
        };
        var task = new GenerationTask
        {
            Template = template,
            Inputs = new() { ["patchName"] = "missing", ["startLine"] = "2", ["endLine"] = "2", ["reward"] = "C" }
        };
        var op = new TableOperationRule { TableKey = "activity" };

        var fragment = new PatchService().BuildPatchFragment(table, task, op);

        Assert.Single(fragment.Rows);
        Assert.Equal("2", fragment.Rows[0].Get("ID"));
        Assert.Equal("C", fragment.Rows[0].Get("Reward"));
        Assert.Equal(2, fragment.SourceStartLine);
        Assert.Equal(2, fragment.SourceEndLine);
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

    [Fact]
    public void Builds_delete_patch_when_template_allows_it()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 活动_奖励 -->", "<Activity ID=\"1\" Reward=\"A\"/>", "<!-- END_PATCH 活动_奖励 -->"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var task = new GenerationTask
        {
            Template = new TaskTemplate { PatchOptions = new PatchTemplateOptions { AllowDeleteRows = true } },
            Inputs = new() { ["patchName"] = "活动_奖励", ["patchModule"] = string.Empty }
        };
        var op = new TableOperationRule { TableKey = "activity" };

        var fragment = new PatchService().BuildDeletePatchFragment(table, task, op);

        Assert.True(fragment.IsDelete);
        Assert.Empty(fragment.Rows);
        Assert.Equal(2, fragment.SourceStartLine);
        Assert.Equal(2, fragment.SourceEndLine);
    }

    [Fact]
    public void Rejects_delete_patch_when_template_disallows_it()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 活动_奖励 -->", "<Activity ID=\"1\" Reward=\"A\"/>", "<!-- END_PATCH 活动_奖励 -->"]);
        var table = new XmlTable { TableKey = "activity", FilePath = path };
        var task = new GenerationTask
        {
            Template = new TaskTemplate { PatchOptions = new PatchTemplateOptions { AllowDeleteRows = false } },
            Inputs = new() { ["patchName"] = "活动_奖励", ["patchModule"] = string.Empty }
        };
        var op = new TableOperationRule { TableKey = "activity" };

        Assert.Throws<InvalidOperationException>(() => new PatchService().BuildDeletePatchFragment(table, task, op));
    }
}
