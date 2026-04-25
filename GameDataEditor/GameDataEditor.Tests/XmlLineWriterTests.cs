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
}
