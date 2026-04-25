using System.Security;
using System.Text;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class XmlLineWriterService
{
    public string BuildElementLine(XmlRow row, List<string> headers, bool selfClosing = false)
    {
        var attributes = new List<string>();
        foreach (var header in headers)
        {
            row.Fields.TryGetValue(header, out var value);
            var escaped = SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
            attributes.Add($"{header}=\"{escaped}\"");
        }

        foreach (var (key, value) in row.Fields.Where(p => !headers.Contains(p.Key, StringComparer.Ordinal)))
        {
            var escaped = SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
            attributes.Add($"{key}=\"{escaped}\"");
        }

        var attrText = string.Join(" ", attributes);
        if (string.IsNullOrWhiteSpace(attrText))
            return selfClosing ? $"<{row.NodeName}/>" : $"<{row.NodeName}>";

        return selfClosing ? $"<{row.NodeName} {attrText}/>" : $"<{row.NodeName} {attrText}>";
    }

    public void ExportAddedRows(XmlTable table, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var lines = table.AddedRows.Select(row => BuildElementLine(row, table.Headers)).ToList();
        File.WriteAllLines(outputPath, lines, Encoding.UTF8);
    }

    public void ExportPatchFragment(PatchFragment fragment, List<string> headers, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var lines = new List<string> { fragment.BeginMarker };
        if (!fragment.IsDelete)
            lines.AddRange(fragment.Rows.Select(row => BuildElementLine(row, headers)));
        lines.Add(fragment.EndMarker);
        File.WriteAllLines(outputPath, lines, Encoding.UTF8);
    }

    public void ExportAll(Dictionary<string, XmlTable> tables, string outputFolder)
    {
        Directory.CreateDirectory(outputFolder);
        foreach (var table in tables.Values)
        {
            if (table.AddedRows.Count > 0)
                ExportAddedRows(table, Path.Combine(outputFolder, $"{table.TableKey}_added.xml"));

            foreach (var fragment in table.PatchFragments)
                ExportPatchFragment(fragment, table.Headers,
                    Path.Combine(outputFolder, $"{table.TableKey}_{SanitizeFileName(fragment.PatchName)}_{(fragment.IsDelete ? "delete" : "patch")}.xml"));
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }
}
