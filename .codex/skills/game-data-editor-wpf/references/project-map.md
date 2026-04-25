# Project Map

Read this only when working inside `d:\XMLEditor` on GameDataEditor.

## Main Files

- `GameDataEditor/GameDataEditor.App/MainWindow.xaml`: main workstation layout, toolbar, quick-fill tab, template designer tabs, result/log area.
- `GameDataEditor/GameDataEditor.App/MainWindow.xaml.cs`: dynamic table tab creation and dialog event handlers.
- `GameDataEditor/GameDataEditor.App/ViewModels/MainViewModel.cs`: app state, commands, template designer collections, import/preview/execute/export orchestration.
- `GameDataEditor/GameDataEditor.App/ViewModels/DisplayModels.cs`: UI-only row/display models.
- `GameDataEditor/GameDataEditor.App/Views/FieldPickerWindow.xaml`: simple table + multi-field picker.
- `GameDataEditor/GameDataEditor.App/Views/RelationPickerWindow.xaml`: source/target relation picker.
- `GameDataEditor/GameDataEditor.App/Views/OperationPickerWindow.xaml`: operation picker; should stay list/multi-select based, not dropdown-only.

## Core Services

- `LargeXmlScannerService`: large XML scanning and tolerant line parsing entry point.
- `SingleLineXmlParser`: malformed/single-line XML attribute parsing.
- `RuleEngine`, `RelationService`, `IdGenerateService`: template-driven generation.
- `PatchService`: BEGIN/END_PATCH marker handling.
- `XmlLineWriterService`: single-line XML output and attribute ordering.
- `ExcelImportService`: ClosedXML task import.
- `TaskQueueExecutor`: ordered preview/execute pipeline.
- `TemplateJsonService`: JSON load/save/serialization.

## Validation

- Tests live in `GameDataEditor/GameDataEditor.Tests`.
- Prefer adding focused tests for core service behavior. UI-only layout changes usually need build verification rather than tests.
