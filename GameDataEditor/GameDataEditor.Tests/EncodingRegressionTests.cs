using System.Text;
using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class EncodingRegressionTests
{
    [Fact]
    public void Template_json_roundtrip_keeps_chinese_readable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        var service = new TemplateJsonService();
        var template = new TaskTemplate
        {
            TemplateId = "cn",
            TemplateName = "红龙宝藏模板",
            Description = "用于生成中文活动道具"
        };

        service.Save(template, path);
        var raw = File.ReadAllText(path, Encoding.UTF8);
        var loaded = service.Load(path);

        Assert.Contains("红龙宝藏模板", raw);
        Assert.Equal("红龙宝藏模板", loaded.TemplateName);
        Assert.Equal("用于生成中文活动道具", loaded.Description);
    }

    [Fact]
    public void Patch_markers_keep_chinese_names_when_read_as_utf8()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xml");
        File.WriteAllLines(path, ["<!-- BEGIN_PATCH 红龙宝藏_奖励 -->", "<Activity ID=\"1\" Reward=\"元宝\"/>", "<!-- END_PATCH 红龙宝藏_奖励 -->"], Encoding.UTF8);

        var rows = new PatchService().LocateRows(path, "红龙宝藏_奖励");

        Assert.Single(rows);
        Assert.Equal("元宝", rows[0].Get("Reward"));
    }
}
