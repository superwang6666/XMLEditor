---
name: game-data-editor-wpf
description: Project-specific workflow for the GameDataEditor Windows WPF game configuration production tool. Use when modifying this repo's WPF UI, template designer, XML/Excel generation workflow, field picker dialogs, quick-fill behavior, export/validation logic, tests, build checks, or git commits for GameDataEditor.
---

# GameDataEditor WPF

## Core Posture

Treat GameDataEditor as a planner-facing production tool, not a generic XML editor. Preserve the workflow: import XML samples, configure templates, fill Excel/manual inputs, preview generated rows by table, execute queue, export only added/Patch snippets.

Before changing behavior, read the relevant local files and prefer existing MVVM/service patterns. For file locations and responsibilities, see `references/project-map.md`.

## Repeated Project Rules

- Keep XML handling large-file safe. Do not introduce full DOM loading for main XML flows.
- Preserve dynamic table/field behavior. Do not hardcode `goods`, `outfit`, or `outfitstar` into generation logic; templates/config may contain examples.
- When UI asks for table or field names, prefer selectable lists over manual text entry. Field selection dialogs should use `ListBox SelectionMode="Extended"` for multi-select, not dropdown-only controls.
- For quick-fill rows, show the field-level reference sample beside each input (`TargetTable + TargetField -> sample value`), not a giant XML line below the grid.
- Keep generated preview/export split by table and preserve source XML attribute order.
- Keep Chinese UI/log text as real UTF-8. If terminal output looks mojibake, verify file bytes/content before rewriting.

## UI Change Pattern

When changing `MainWindow.xaml` or dialogs:

1. Preserve existing bindings, command names, and code-behind event handlers unless intentionally changing behavior.
2. Keep the planner workstation layout: left side for XML/mode/tasks/template editing, right side for result tabs and logs.
3. Logs should remain visible and relatively small; generated/preview data should get the main area.
4. For field chooser windows:
   - Use list panels for tables/fields.
   - Support Ctrl/Shift multi-select for fields.
   - Batch-create rows where useful.
   - Log what was added or why nothing was added.
5. Avoid nested decorative cards. Use GroupBox/TabControl/DataGrid in a utilitarian layout.

## Validation Pattern

After code changes, run both checks from repo root, using a local CLI home and isolated app output to avoid locked running app files:

```powershell
$env:DOTNET_CLI_HOME='D:\XMLEditor\.dotnet_home'; $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'; dotnet test GameDataEditor\GameDataEditor.Tests\GameDataEditor.Tests.csproj -m:1
$env:DOTNET_CLI_HOME='D:\XMLEditor\.dotnet_home'; $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'; dotnet build GameDataEditor\GameDataEditor.App\GameDataEditor.App.csproj -m:1 -p:BaseOutputPath=D:\XMLEditor\.verify_build\app\
```

NuGet vulnerability warnings from unavailable `https://api.nuget.org/v3/index.json` are non-blocking if restore/build/test otherwise succeed.

## Git Pattern

The user often edits sample XML files manually. Before committing:

- Run `git status --short`.
- Stage only files related to the requested code/UI change.
- Do not stage `goods.xml`, `outfit.xml`, `outfitstar.xml`, or `templateTest/` unless explicitly requested.
- Use short, descriptive commit messages such as `ui: ...`, `fix: ...`, or `feat: ...`.
- Mention the commit hash and validation results in the final response.

## Common Tasks

### Add or adjust a field picker

- Reuse `Views/FieldPickerWindow.xaml` for simple table + multi-field selection.
- Use specialized windows when the choice has structure, such as relation source/target or operation ID/loop fields.
- Add ViewModel methods that accept table keys and `IEnumerable<string>` fields; avoid doing generation logic in code-behind.

### Adjust quick-fill samples

- Update `ManualInputRow` display fields and `RefreshManualInputs`/sample refresh logic in `MainViewModel`.
- Source samples from `XmlTable.PreviewRows.LastOrDefault()` using the target table and field.
- Keep the grid editable only for user values; target table/field and sample columns should be read-only.

### Change template designer grids

- Keep existing collections in `MainViewModel` as the source of truth.
- If adding batch actions, add a small button above the grid plus a VM method that logs the result.
- Apply/save must still flow through `ApplyDesignerToTemplate()` and `TemplateJsonService`.
