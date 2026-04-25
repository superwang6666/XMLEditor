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

        row.NodeName = match.Groups["name"].Value;
        var attributesText = match.Groups["attrs"].Value;
        foreach (Match attr in AttributeRegex.Matches(attributesText))
        {
            row.Fields[attr.Groups["name"].Value] = attr.Groups["value"].Value;
        }

        // Some source files contain malformed empty attributes such as A=" B="".
        // Preserve the field name anyway so generated export lines stay column-aligned.
        foreach (Match attrName in AttributeNameRegex.Matches(attributesText))
            row.Fields.TryAdd(attrName.Groups["name"].Value, string.Empty);

        return row.Fields.Count > 0;
    }
}
