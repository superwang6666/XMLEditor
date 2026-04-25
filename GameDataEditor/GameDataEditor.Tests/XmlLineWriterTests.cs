using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class XmlLineWriterTests
{
    [Fact]
    public void Writes_single_line_non_self_closed()
    {
        var row = new XmlRow { NodeName = "Item", Fields = { ["ID"] = "1", ["Name"] = "A&B" } };
        var line = new XmlLineWriterService().BuildElementLine(row, ["ID", "Name"]);

        Assert.Equal("<Item ID=\"1\" Name=\"A&amp;B\">", line);
    }

    [Fact]
    public void Writes_empty_attributes_for_missing_headers()
    {
        var row = new XmlRow { NodeName = "Item", Fields = { ["ID"] = "1" } };
        var line = new XmlLineWriterService().BuildElementLine(row, ["ID", "Name", "IconCode"]);

        Assert.Equal("<Item ID=\"1\" Name=\"\" IconCode=\"\">", line);
    }

    [Fact]
    public void Exports_multiple_patch_fragments_with_unique_filenames()
    {
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var table = new XmlTable
        {
            TableKey = "activity",
            Headers = ["ID"],
            PatchFragments =
            [
                new PatchFragment { TableKey = "activity", PatchName = "A", Rows = [new XmlRow { NodeName = "Item", Fields = { ["ID"] = "1" } }] },
                new PatchFragment { TableKey = "activity", PatchName = "B", Rows = [new XmlRow { NodeName = "Item", Fields = { ["ID"] = "2" } }] }
            ]
        };

        new XmlLineWriterService().ExportAll(new Dictionary<string, XmlTable> { ["activity"] = table }, output);

        Assert.True(File.Exists(Path.Combine(output, "activity_A_patch.xml")));
        Assert.True(File.Exists(Path.Combine(output, "activity_B_patch.xml")));
    }

    [Fact]
    public void Delete_patch_exports_empty_marker_block()
    {
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "delete.xml");
        var fragment = new PatchFragment
        {
            TableKey = "activity",
            PatchName = "活动_奖励",
            IsDelete = true,
            Rows = [new XmlRow { NodeName = "Activity", Fields = { ["ID"] = "1" } }]
        };

        new XmlLineWriterService().ExportPatchFragment(fragment, ["ID"], output);

        var lines = File.ReadAllLines(output);
        Assert.Equal(["<!-- BEGIN_PATCH 活动_奖励 -->", "<!-- END_PATCH 活动_奖励 -->"], lines);
    }
}
