using GameDataEditor.Core.Enums;

namespace GameDataEditor.Core.Models;

public class IdRule
{
    public string TableKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = "ID";
    public string Mode { get; set; } = "AutoIncrement";
    public long StartValue { get; set; }
    public long Step { get; set; } = 1;
}

public class RelationRule
{
    public string SourceTable { get; set; } = string.Empty;
    public string SourceField { get; set; } = string.Empty;
    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    public RuleType RuleType { get; set; } = RuleType.Copy;
    public string? Value { get; set; }
    public string? Expression { get; set; }
    public decimal Multiplier { get; set; } = 1;
    public string Separator { get; set; } = string.Empty;
    public List<string> Parts { get; set; } = new();
}

public class FormulaRule
{
    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    public string Expression { get; set; } = string.Empty;
}

public class ExcelMapping
{
    public string ExcelColumn { get; set; } = string.Empty;
    public string InputKey { get; set; } = string.Empty;
    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    public string DefaultValue { get; set; } = string.Empty;
    public bool Required { get; set; }
}

public class FieldDefaultRule
{
    public string TableKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
}

public class PatchTemplateOptions
{
    public string MarkerFormat { get; set; } = "ChineseName";
    public bool UseMarkerFirst { get; set; } = true;
    public bool FallbackToLineRange { get; set; } = true;
    public bool AllowAppendRows { get; set; } = true;
    public bool AllowDeleteRows { get; set; }
    public bool AllowRenameNode { get; set; }
}
