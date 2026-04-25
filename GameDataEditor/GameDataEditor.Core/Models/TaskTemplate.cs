using GameDataEditor.Core.Enums;

namespace GameDataEditor.Core.Models;

public class TaskTemplate
{
    public string TemplateId { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TemplateMode Mode { get; set; } = TemplateMode.Add;
    public List<string> SourceXmlFiles { get; set; } = new();
    public List<string> RequiredTables { get; set; } = new();
    public string MainTable { get; set; } = string.Empty;
    public string MainIdField { get; set; } = "ID";
    public List<TableOperationRule> Operations { get; set; } = new();
    public Dictionary<string, Dictionary<string, string>> DefaultValues { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> LockedFields { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<string>> RequiredFields { get; set; } = new(StringComparer.Ordinal);
    public List<IdRule> IdRules { get; set; } = new();
    public List<RelationRule> Relations { get; set; } = new();
    public List<ExcelMapping> ExcelMappings { get; set; } = new();
    public List<FormulaRule> FormulaRules { get; set; } = new();
    public PatchTemplateOptions? PatchOptions { get; set; }

    public bool IsFieldLocked(string tableKey, string fieldName) =>
        LockedFields.TryGetValue(tableKey, out var fields)
        && fields.Contains(fieldName, StringComparer.Ordinal);
}
