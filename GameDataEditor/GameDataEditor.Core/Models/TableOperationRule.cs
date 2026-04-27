using GameDataEditor.Core.Enums;

namespace GameDataEditor.Core.Models;

public class TableOperationRule
{
    public string OperationId { get; set; } = string.Empty;
    public OperationType OperationType { get; set; } = OperationType.Add;
    public string TableKey { get; set; } = string.Empty;
    public string RowNodeName { get; set; } = string.Empty;
    public int RowCount { get; set; } = 1;
    public string? LoopField { get; set; }
    public int? LoopStart { get; set; }
    public int? LoopEnd { get; set; }
    public string? LoopStartInputKey { get; set; }
    public string? LoopEndInputKey { get; set; }
    public string IdField { get; set; } = "ID";
    public string? LoopTableKey { get; set; }
    public string? PatchNameInputKey { get; set; }
    public string? PatchModuleInputKey { get; set; }
    public string? StartLineInputKey { get; set; }
    public string? EndLineInputKey { get; set; }
}
