using System.Xml;
using System.Text;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public class LargeXmlScannerService
{
    private readonly SingleLineXmlParser _lineParser = new();

    public XmlTable Scan(
        string filePath,
        string? tableKey = null,
        int previewLimit = 50,
        int headerScanLimit = 100,
        List<string>? uniqueFields = null,
        List<string>? idFields = null)
    {
        uniqueFields ??= new() { "ID" };
        idFields ??= new() { "ID" };

        try
        {
            return ScanWithXmlReader(filePath, tableKey, previewLimit, headerScanLimit, uniqueFields, idFields);
        }
        catch (XmlException)
        {
            return ScanByLine(filePath, tableKey, previewLimit, headerScanLimit, uniqueFields, idFields);
        }
    }

    private XmlTable CreateTable(string filePath, string? tableKey, List<string> uniqueFields, List<string> idFields)
    {
        var fileName = Path.GetFileName(filePath);
        var table = new XmlTable
        {
            FilePath = filePath,
            FileName = fileName,
            TableKey = string.IsNullOrWhiteSpace(tableKey) ? Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant() : tableKey
        };

        foreach (var field in uniqueFields)
            table.UniqueIndexes[field] = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in idFields)
            table.MaxIdsByField[field] = 0;

        return table;
    }

    private XmlTable ScanWithXmlReader(string filePath, string? tableKey, int previewLimit, int headerScanLimit, List<string> uniqueFields, List<string> idFields)
    {
        var table = CreateTable(filePath, tableKey, uniqueFields, idFields);
        using var reader = XmlReader.Create(filePath, new XmlReaderSettings
        {
            IgnoreWhitespace = true,
            IgnoreComments = false,
            ConformanceLevel = ConformanceLevel.Fragment
        });

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || !reader.HasAttributes)
                continue;

            var row = new XmlRow
            {
                NodeName = reader.Name,
                SourceTableKey = table.TableKey,
                SourceLineNumber = table.RowCount + 1
            };

            while (reader.MoveToNextAttribute())
                row.Fields[reader.Name] = reader.Value;

            AddRowToScan(table, row, previewLimit, headerScanLimit, uniqueFields, idFields);
            reader.MoveToElement();
        }

        return table;
    }

    private XmlTable ScanByLine(string filePath, string? tableKey, int previewLimit, int headerScanLimit, List<string> uniqueFields, List<string> idFields)
    {
        var table = CreateTable(filePath, tableKey, uniqueFields, idFields);
        foreach (var line in File.ReadLines(filePath, Encoding.UTF8))
        {
            if (!_lineParser.TryParse(line, out var row))
                continue;

            row.SourceTableKey = table.TableKey;
            row.SourceLineNumber = table.RowCount + 1;
            AddRowToScan(table, row, previewLimit, headerScanLimit, uniqueFields, idFields);
        }

        return table;
    }

    private static void AddRowToScan(XmlTable table, XmlRow row, int previewLimit, int headerScanLimit, List<string> uniqueFields, List<string> idFields)
    {
        table.RowCount++;
        if (string.IsNullOrWhiteSpace(table.RowNodeName))
            table.RowNodeName = row.NodeName;

        foreach (var (name, value) in row.Fields)
        {
            if (table.RowCount <= headerScanLimit && !table.Headers.Contains(name, StringComparer.Ordinal))
                table.Headers.Add(name);

            if (uniqueFields.Contains(name, StringComparer.Ordinal))
                table.UniqueIndexes[name].Add(value);

            if (idFields.Contains(name, StringComparer.Ordinal) && long.TryParse(value, out var id))
                table.MaxIdsByField[name] = Math.Max(table.MaxIdsByField.GetValueOrDefault(name), id);
        }

        if (table.RowCount <= previewLimit)
            table.PreviewRows.Add(row);
    }
}
