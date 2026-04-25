using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public static class PatchNameResolver
{
    public static string Resolve(GenerationTask task, TableOperationRule operation)
    {
        var name = GetInput(task, operation.PatchNameInputKey, WellKnownInputKeys.PatchName);
        var module = GetInput(task, operation.PatchModuleInputKey, WellKnownInputKeys.PatchModule);
        return string.IsNullOrWhiteSpace(module) ? name : $"{name}_{module}";
    }

    public static string GetInput(GenerationTask task, string? configuredKey, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(configuredKey) && task.Inputs.TryGetValue(configuredKey, out var value))
            return value;
        return task.Inputs.GetValueOrDefault(fallback, "未命名Patch");
    }
}
