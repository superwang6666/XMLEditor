namespace GameDataEditor.Core.Models;

public class ValidationMessage
{
    public string Level { get; set; } = "Error";
    public string Message { get; set; } = string.Empty;
    public string? TableKey { get; set; }
    public string? TaskId { get; set; }
    public string? FieldName { get; set; }
}
