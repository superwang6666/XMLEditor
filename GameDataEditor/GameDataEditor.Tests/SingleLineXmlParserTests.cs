using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class SingleLineXmlParserTests
{
    [Fact]
    public void Parses_realistic_single_line()
    {
        var ok = new SingleLineXmlParser().TryParse("<Item ID=\"25001378\" Title=\"DARK\" Title_zh=\"黑暗\">", out var row);

        Assert.True(ok);
        Assert.Equal("Item", row.NodeName);
        Assert.Equal("25001378", row.Get("ID"));
        Assert.Equal("黑暗", row.Get("Title_zh"));
    }
}
