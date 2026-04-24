using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class TemplateTests
{
    [Fact]
    public void Loads_title_template()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "GameDataEditor.Config", "templates", "title_template.json"));
        var template = new TemplateJsonService().Load(path);

        Assert.Equal("title", template.TemplateId);
        Assert.Equal(3, template.Operations.Count);
    }
}
