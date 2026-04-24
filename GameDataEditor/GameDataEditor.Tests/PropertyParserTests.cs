using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class PropertyParserTests
{
    [Fact]
    public void Parses_and_builds_property()
    {
        var service = new PropertyParserService();
        var entries = service.Parse("250,400|249,400");

        Assert.Equal(2, entries.Count);
        Assert.True(service.IsValid(service.Build(entries), out _));
    }
}
