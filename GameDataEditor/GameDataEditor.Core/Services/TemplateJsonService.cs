using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class TemplateJsonService
{
    private readonly JsonSerializerOptions _options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public TaskTemplate Load(string path) => Deserialize(File.ReadAllText(path, System.Text.Encoding.UTF8));

    public List<TaskTemplate> LoadFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return new();

        return Directory.GetFiles(folder, "*.json")
            .Select(Load)
            .Where(t => !string.IsNullOrWhiteSpace(t.TemplateId))
            .ToList();
    }

    public void Save(TaskTemplate template, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Serialize(template), System.Text.Encoding.UTF8);
    }

    public TaskTemplate Deserialize(string json) =>
        JsonSerializer.Deserialize<TaskTemplate>(json, _options) ?? new TaskTemplate();

    public string Serialize(TaskTemplate template) => JsonSerializer.Serialize(template, _options);

    public bool TryDeserialize(string json, out TaskTemplate template, out string error)
    {
        try
        {
            template = Deserialize(json);
            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            template = new TaskTemplate();
            error = ex.Message;
            return false;
        }
    }
}
