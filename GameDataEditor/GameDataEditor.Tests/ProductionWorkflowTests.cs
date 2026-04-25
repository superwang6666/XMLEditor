using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;

namespace GameDataEditor.Tests;

public class ProductionWorkflowTests
{
    [Fact]
    public void Title_template_generates_goods_outfit_and_outfitstar_rows()
    {
        var templatePath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..",
            "GameDataEditor.Config",
            "templates",
            "title_template.json"));
        var template = new TemplateJsonService().Load(templatePath);
        var task = new GenerationTask
        {
            Sequence = 1,
            TemplateId = template.TemplateId,
            Template = template,
            Inputs = new()
            {
                ["titleZh"] = "红龙宝藏",
                ["titleEn"] = "RED.DRAGON.TREASURE",
                ["property"] = "250,400|249,400",
                ["zhanLi"] = "80000"
            }
        };
        var tables = new Dictionary<string, XmlTable>
        {
            ["goods"] = CreateTable("goods", "Item", 25001380),
            ["outfit"] = CreateTable("outfit", "DuiHuan", 25001380),
            ["outfitstar"] = CreateTable("outfitstar", "OutFitStar", 17980)
        };

        var messages = new TaskQueueExecutor().Preview(task, tables);

        Assert.DoesNotContain(messages, m => m.Level == "Error");
        Assert.Equal(7, task.PreviewAddedRows.Count);
        Assert.Contains(task.PreviewAddedRows, r => r.SourceTableKey == "goods" && r.Get("Title_zh") == "红龙宝藏");
        Assert.Contains(task.PreviewAddedRows, r => r.SourceTableKey == "outfit" && r.Get("FashionID") == "25001381");
        Assert.Equal(["1", "2", "3", "4", "5"], task.PreviewAddedRows.Where(r => r.SourceTableKey == "outfitstar").Select(r => r.Get("StarLevel")).ToArray());
    }

    private static XmlTable CreateTable(string tableKey, string rowNode, long maxId) => new()
    {
        TableKey = tableKey,
        RowNodeName = rowNode,
        Headers = ["ID"],
        MaxIdsByField = { ["ID"] = maxId },
        UniqueIndexes = { ["ID"] = [] }
    };
}
