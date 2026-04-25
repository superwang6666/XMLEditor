namespace GameDataEditor.Core.Models;

public class GenerationTask
{
    public string TaskId { get; set; } = Guid.NewGuid().ToString("N");
    public int Sequence { get; set; }
    public string TaskName { get; set; } = string.Empty;
    public string TemplateId { get; set; } = string.Empty;
    public TaskTemplate? Template { get; set; }
    public string TemplateName => string.IsNullOrWhiteSpace(Template?.TemplateName) ? TemplateId : Template.TemplateName;
    public Dictionary<string, string> Inputs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Enums.TaskStatus Status { get; set; } = Enums.TaskStatus.Pending;
    public List<XmlRow> PreviewAddedRows { get; set; } = new();
    public List<PatchFragment> PreviewPatchFragments { get; set; } = new();
    public List<ValidationMessage> Messages { get; set; } = new();
    public string Error { get; set; } = string.Empty;
}
