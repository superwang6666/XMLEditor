using GameDataEditor.Core.Models;
using GameDataEditor.Core.Services;
using GameDataEditor.Core.Enums;

namespace GameDataEditor.Tests;

public class RelationServiceTests
{
    [Fact]
    public void Applies_formula_and_excel_relation_rules()
    {
        var template = new TaskTemplate
        {
            Relations =
            [
                new RelationRule { RuleType = RuleType.Excel, Value = "inputName", TargetTable = "goods", TargetField = "Name" },
                new RelationRule { RuleType = RuleType.Formula, Expression = "{goods.ID}-{inputName}", TargetTable = "goods", TargetField = "Code" }
            ]
        };
        var row = new XmlRow { SourceTableKey = "goods", NodeName = "Item", Fields = { ["ID"] = "100" } };
        var rows = new Dictionary<string, List<XmlRow>> { ["goods"] = [row] };

        new RelationService().Apply(template, rows, new Dictionary<string, string> { ["inputName"] = "Dark" });

        Assert.Equal("Dark", row.Get("Name"));
        Assert.Equal("100-Dark", row.Get("Code"));
    }
}
