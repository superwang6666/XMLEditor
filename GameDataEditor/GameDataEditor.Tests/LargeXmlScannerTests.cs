using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class LargeXmlScannerTests
{
    [Fact]
    public void Scans_standard_fragment()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<Item ID=\"1\" Name=\"A\"/>", "<Item ID=\"2\" IconCode=\"100\"/>"]);

        var table = new LargeXmlScannerService().Scan(path, "goods");

        Assert.Equal(2, table.RowCount);
        Assert.Equal("Item", table.RowNodeName);
        Assert.Equal(["ID", "Name", "IconCode"], table.Headers);
        Assert.Equal(2, table.MaxIdsByField["ID"]);
        Assert.Equal(2, table.PreviewRows.Count);
    }

    [Fact]
    public void Falls_back_for_non_self_closed_lines()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["<Item ID=\"10\" Name=\"A\">", "<Item ID=\"11\" Name=\"B\">"]);

        var table = new LargeXmlScannerService().Scan(path, "goods");

        Assert.Equal(2, table.RowCount);
        Assert.Equal(11, table.MaxIdsByField["ID"]);
    }
}
