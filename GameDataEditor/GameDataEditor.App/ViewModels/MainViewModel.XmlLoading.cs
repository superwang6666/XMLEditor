using System.IO;
using GameDataEditor.Core.Enums;
using GameDataEditor.Core.Models;

namespace GameDataEditor.App.ViewModels;

public partial class MainViewModel
{
    public List<XmlTable> LoadXmlFiles(IEnumerable<string> files)
    {
        var loadedTables = new List<XmlTable>();
        foreach (var file in files.Where(File.Exists))
        {
            try
            {
                var firstPass = _scanner.Scan(file, Path.GetFileNameWithoutExtension(file).ToLowerInvariant(), previewLimit: 1, headerScanLimit: 1);
                var tableKey = _tableDetect.DetectTableKey(file, firstPass.RowNodeName);
                var table = _scanner.Scan(file, tableKey);
                _tables[table.TableKey] = table;
                UpsertTableDisplay(table);
                RefreshAvailableTables();
                RefreshPreviewRows();
                RefreshManualInputSamples();
                RefreshReferencePreview();
                Log($"已加载 {table.FileName}，识别为 {table.TableKey}，共 {table.RowCount} 行。");
                loadedTables.Add(table);
            }
            catch (Exception ex)
            {
                Log($"加载 XML 失败 {Path.GetFileName(file)}：{ex.Message}");
            }
        }

        return loadedTables;
    }

    private void CreateTemplateFromXmlTables(IReadOnlyCollection<XmlTable> tables)
    {
        if (tables.Count == 0)
            return;

        var tableKeys = tables.Select(t => t.TableKey).Distinct(StringComparer.Ordinal).ToList();
        var mainTable = tables.First();
        var idBase = $"custom_{DateTime.Now:yyyyMMdd_HHmmss}";
        var template = new TaskTemplate
        {
            TemplateId = idBase,
            TemplateName = $"{Path.GetFileNameWithoutExtension(mainTable.FileName)}模板",
            Description = $"由导入 XML 创建：{string.Join(", ", tables.Select(t => t.FileName))}",
            Mode = TemplateMode.Add,
            SourceXmlFiles = tables.Select(t => t.FilePath).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RequiredTables = tableKeys,
            MainTable = mainTable.TableKey,
            MainIdField = ResolveIdField(mainTable),
            Operations = tables.Select((table, index) => new TableOperationRule
            {
                OperationId = $"op_{index + 1}",
                OperationType = OperationType.Add,
                TableKey = table.TableKey,
                RowNodeName = table.RowNodeName,
                RowCount = 1,
                IdField = ResolveIdField(table)
            }).ToList(),
            PatchOptions = new PatchTemplateOptions()
        };

        AddTemplate(template);
        SaveTemplateToUserFolder(template);
        Log($"已根据导入 XML 创建模板：{template.TemplateName}（{template.TemplateId}）。");
    }

    private void LoadXmlFilesForSelectedTemplate()
    {
        if (GetSelectedTemplate() is not { SourceXmlFiles.Count: > 0 } template)
            return;

        var files = template.SourceXmlFiles
            .Select(ResolveTemplateXmlPath)
            .OfType<string>()
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var missingCount = template.SourceXmlFiles.Count - files.Count;
        if (files.Count > 0)
        {
            LoadXmlFiles(files);
            AutoFillConstantDefaultsAndLocks(template);
            LoadDesignerFromSelectedTemplate();
            Log($"已为模板自动加载 XML：{template.TemplateName}（{files.Count} 个文件）。");
        }

        if (missingCount > 0)
            Log($"模板 {template.TemplateName} 有 {missingCount} 个 XML 文件路径不存在，请重新新建或保存模板。");
    }

    private void AutoFillConstantDefaultsAndLocks(TaskTemplate template)
    {
        var sampleSize = Math.Max(2, _settings.ConstantValueSampleRows);
        var relevantTables = template.RequiredTables
            .Concat(template.Operations.Select(o => o.TableKey))
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var added = 0;
        foreach (var tableKey in relevantTables)
        {
            if (!_tables.TryGetValue(tableKey, out var table))
                continue;

            var sampleRows = table.PreviewRows.Take(sampleSize).ToList();
            if (sampleRows.Count < 2)
                continue;

            foreach (var field in table.Headers
                         .Concat(sampleRows.SelectMany(r => r.Fields.Keys))
                         .Where(f => !string.IsNullOrWhiteSpace(f))
                         .Distinct(StringComparer.Ordinal))
            {
                if (IsGeneratedOrUserInputField(template, tableKey, field))
                    continue;

                var values = sampleRows
                    .Select(row => row.Fields.TryGetValue(field, out var value) ? value : null)
                    .ToList();
                if (values.Any(value => string.IsNullOrWhiteSpace(value)))
                    continue;

                var distinctValues = values.Distinct(StringComparer.Ordinal).ToList();
                if (distinctValues.Count != 1)
                    continue;

                var existing = template.FieldDefaults.FirstOrDefault(r =>
                    string.Equals(r.TableKey, tableKey, StringComparison.Ordinal) &&
                    string.Equals(r.FieldName, field, StringComparison.Ordinal));
                if (existing is null)
                {
                    template.FieldDefaults.Add(new FieldDefaultRule { TableKey = tableKey, FieldName = field, Value = distinctValues[0]!, IsLocked = true });
                    added++;
                }
                else if (string.IsNullOrEmpty(existing.Value))
                {
                    existing.Value = distinctValues[0]!;
                    added++;
                }
            }
        }

        if (added > 0)
            Log($"已从 XML 前 {sampleSize} 行自动识别默认且锁定字段：{added} 个。");
    }

    private static bool IsGeneratedOrUserInputField(TaskTemplate template, string tableKey, string field)
    {
        if (field.Equals(template.MainIdField, StringComparison.OrdinalIgnoreCase) ||
            field.Equals("ID", StringComparison.OrdinalIgnoreCase) ||
            field.EndsWith("id", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return template.IdRules.Any(r => r.TableKey == tableKey && r.FieldName == field)
            || template.Operations.Any(o => o.TableKey == tableKey && (o.IdField == field || o.LoopField == field))
            || template.ExcelMappings.Any(m => m.TargetTable == tableKey && m.TargetField == field)
            || template.Relations.Any(r => r.TargetTable == tableKey && r.TargetField == field);
    }

    private static string ResolveIdField(XmlTable table)
    {
        if (table.MaxIdsByField.Count > 0)
            return table.MaxIdsByField.Keys.First();

        return table.Headers.FirstOrDefault(h => string.Equals(h, "ID", StringComparison.OrdinalIgnoreCase))
            ?? table.Headers.FirstOrDefault(h => h.EndsWith("id", StringComparison.OrdinalIgnoreCase))
            ?? "ID";
    }
}
