using System.Text.RegularExpressions;
using GameDataEditor.Core.Models;

namespace GameDataEditor.Core.Services;

public partial class SingleLineXmlParser
{
    private static readonly Regex NodeRegex = new(@"^\s*<(?<name>[A-Za-z_][\w:.-]*)\s*(?<attrs>.*?)(/?)>\s*$", RegexOptions.Compiled);
    private static readonly Regex AttributeRegex = new(@"(?<name>[A-Za-z_][\w:.-]*)\s*=\s*""(?<value>[^""]*)""", RegexOptions.Compiled);

    public bool TryParse(string line, out XmlRow row)
    {
        row = new XmlRow();
        if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("<!--", StringComparison.Ordinal))
            return false;

        var match = NodeRegex.Match(line);
        if (!match.Success)
            return false;

        row.NodeName = match.Groups["name"].Value;
        foreach (Match attr in AttributeRegex.Matches(match.Groups["attrs"].Value))
        {
            row.Fields[attr.Groups["name"].Value] = attr.Groups["value"].Value;
        }

        return row.Fields.Count > 0;
    }
}
