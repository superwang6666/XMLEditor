using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;
using GameDataEditor.Core.Enums;

namespace GameDataEditor.Tests;

public class RelationServiceTests
{
    [Fact]
    public void AutoId_relation_generates_next_target_id()
    {
        var template = new TaskTemplate
        {
            Relations =
            [
                new RelationRule
                {
                    TargetTable = "goods",
                    TargetField = "ChildID",
                    RuleType = RuleType.AutoId
                }
            ]
        };
        var rows = new Dictionary<string, List<XmlRow>>(StringComparer.Ordinal)
        {
            ["goods"] = [new XmlRow { SourceTableKey = "goods" }, new XmlRow { SourceTableKey = "goods" }]
        };
        var tables = new Dictionary<string, XmlTable>(StringComparer.Ordinal)
        {
            ["goods"] = new() { TableKey = "goods", MaxIdsByField = { ["ChildID"] = 20 } }
        };

        new RelationService().Apply(template, rows, tables, new IdGenerateService());

        Assert.Equal("21", rows["goods"][0].Get("ChildID"));
        Assert.Equal("22", rows["goods"][1].Get("ChildID"));
    }

    [Fact]
    public void Applies_formula_and_excel_relation_rules()
    {
        var template = new TaskTemplate
        {
            Relations =
            [
                new RelationRule { RuleType = RuleType.Formula, Expression = "{inputName}", TargetTable = "goods", TargetField = "Name" },
                new RelationRule { RuleType = RuleType.Formula, Expression = "{goods.ID}-{inputName}", TargetTable = "goods", TargetField = "Code" }
            ]
        };
        var row = new XmlRow { SourceTableKey = "goods", NodeName = "Item", Fields = { ["ID"] = "100" } };
        var rows = new Dictionary<string, List<XmlRow>> { ["goods"] = [row] };

        new RelationService().Apply(
            template,
            rows,
            new Dictionary<string, XmlTable> { ["goods"] = new() { TableKey = "goods" } },
            new IdGenerateService(),
            new Dictionary<string, string> { ["inputName"] = "Dark" });

        Assert.Equal("Dark", row.Get("Name"));
        Assert.Equal("100-Dark", row.Get("Code"));
    }
}
