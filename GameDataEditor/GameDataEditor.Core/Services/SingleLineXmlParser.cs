using System.Text.RegularExpressions;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public partial class SingleLineXmlParser
{
    private static readonly Regex NodeRegex = new(@"^\s*<(?<name>[A-Za-z_][\w:.-]*)\s*(?<attrs>.*?)(/?)>\s*$", RegexOptions.Compiled);
    private static readonly Regex AttributeRegex = new(@"(?<name>[A-Za-z_][\w:.-]*)\s*=\s*""(?<value>[^""]*)""", RegexOptions.Compiled);
    private static readonly Regex AttributeNameRegex = new(@"(?<name>[A-Za-z_][\w:.-]*)\s*=", RegexOptions.Compiled);

    public bool TryParse(string line, out XmlRow row)
    {
        row = new XmlRow();
        if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("<!--", StringComparison.Ordinal))
            return false;

        var match = NodeRegex.Match(line);
        if (!match.Success)
            return false;

        var attributesText = match.Groups["attrs"].Value;
        var values = AttributeRegex.Matches(attributesText)
            .Cast<Match>()
            .GroupBy(attr => attr.Groups["name"].Value, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.First().Groups["value"].Value,
                StringComparer.Ordinal);

        row.NodeName = match.Groups["name"].Value;
        foreach (Match attrName in AttributeNameRegex.Matches(attributesText))
        {
            var name = attrName.Groups["name"].Value;
            row.Fields.TryAdd(name, values.GetValueOrDefault(name, string.Empty));
        }

        return row.Fields.Count > 0;
    }
}
