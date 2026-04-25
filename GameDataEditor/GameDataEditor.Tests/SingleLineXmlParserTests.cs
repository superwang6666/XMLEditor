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

    [Fact]
    public void Keeps_malformed_attribute_names_for_export_alignment()
    {
        var parser = new SingleLineXmlParser();

        Assert.True(parser.TryParse("<Item ID=\"1\" ToZhuanSheng=\" ToLevel=\"\" Strength=\" Dexterity=\"\" Intelligence=\"\">", out var row));

        Assert.True(row.Fields.ContainsKey("ToZhuanSheng"));
        Assert.True(row.Fields.ContainsKey("ToLevel"));
        Assert.True(row.Fields.ContainsKey("Strength"));
        Assert.True(row.Fields.ContainsKey("Dexterity"));
        Assert.True(row.Fields.ContainsKey("Intelligence"));
    }

    [Fact]
    public void Preserves_attribute_name_order_from_source_text()
    {
        var parser = new SingleLineXmlParser();

        Assert.True(parser.TryParse("<Item ID=\"1\" ToZhuanSheng=\" ToLevel=\"\" ToOccupation=\"0\" Strength=\" Dexterity=\"\" Intelligence=\"\">", out var row));

        Assert.Equal(
            ["ID", "ToZhuanSheng", "ToLevel", "ToOccupation", "Strength", "Dexterity", "Intelligence"],
            row.Fields.Keys.ToArray());
    }
}
