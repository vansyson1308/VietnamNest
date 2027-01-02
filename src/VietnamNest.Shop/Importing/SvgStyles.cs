using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// The style of SVG elements: inline, then the file's simple style rules, then attributes, as CSS ranks them.
/// </summary>
internal sealed class SvgStyles
{
    private static readonly TimeSpan RegexTime = TimeSpan.FromSeconds(1);

    private static readonly Regex Comment = new(@"/\*.*?\*/",
        RegexOptions.CultureInvariant | RegexOptions.Singleline, RegexTime);

    private static readonly Regex Rule = new(@"([^{}]+)\{([^{}]*)\}", RegexOptions.CultureInvariant, RegexTime);

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["black"] = "#000000",
        ["white"] = "#FFFFFF",
        ["red"] = "#FF0000",
        ["green"] = "#008000",
        ["lime"] = "#00FF00",
        ["blue"] = "#0000FF",
        ["yellow"] = "#FFFF00",
        ["cyan"] = "#00FFFF",
        ["aqua"] = "#00FFFF",
        ["magenta"] = "#FF00FF",
        ["fuchsia"] = "#FF00FF",
        ["orange"] = "#FFA500",
        ["gray"] = "#808080",
        ["grey"] = "#808080",
        ["silver"] = "#C0C0C0",
        ["navy"] = "#000080",
        ["maroon"] = "#800000",
        ["purple"] = "#800080",
        ["teal"] = "#008080",
        ["olive"] = "#808000",
        ["currentColor"] = "#000000",
    };

    // ".cut", "#outline" or "path" to what its rules set; a later rule wins.
    private readonly Dictionary<string, Dictionary<string, string>> rules = [];

    public SvgStyles(XElement root)
    {
        foreach (var style in root.Descendants().Where(element => element.Name.LocalName == "style"))
        {
            foreach (Match rule in Rule.Matches(Comment.Replace(style.Value, "")))
            {
                var set = Declarations(rule.Groups[2].Value);
                foreach (var selector in rule.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries))
                {
                    if (!rules.TryGetValue(selector, out var known))
                        rules.Add(selector, known = []);
                    foreach (var (name, value) in set)
                        known[name] = value;
                }
            }
        }
    }

    /// <summary>What the element itself sets; null when it leaves it to its parent.</summary>
    public string? Of(XElement element, string name)
    {
        var value = Inline(element, name)
            ?? FromRule("#" + element.Attribute("id")?.Value, name)
            ?? FromClasses(element, name)
            ?? FromRule(element.Name.LocalName, name)
            ?? element.Attribute(name)?.Value.Trim();
        return value is null or "" or "inherit" ? null : value;
    }

    /// <summary>"#RRGGBB" when the color can be told, otherwise the text itself.</summary>
    public static string ColorName(string value)
    {
        if (Names.TryGetValue(value, out var known))
            return known;
        if (value.StartsWith('#') && value.Length == 4)
            return string.Concat("#", new string(value[1], 2), new string(value[2], 2), new string(value[3], 2))
                .ToUpperInvariant();
        if (value.StartsWith('#'))
            return value.ToUpperInvariant();
        if (!value.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
            return value.StartsWith("url", StringComparison.OrdinalIgnoreCase) ? "màu chuyển" : value;

        var parts = value[(value.IndexOf('(') + 1)..].TrimEnd(')', ' ')
            .Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 3 ? value : "#" + string.Concat(parts.Take(3).Select(Channel));
    }

    private static string Channel(string text)
    {
        var isShare = text.EndsWith('%');
        _ = double.TryParse(text.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value);
        return ((int)Math.Clamp(Math.Round(isShare ? value * 2.55 : value), 0, 255)).ToString("X2");
    }

    private static string? Inline(XElement element, string name) =>
        element.Attribute("style") is { } style && Declarations(style.Value).TryGetValue(name, out var value)
            ? value
            : null;

    private string? FromClasses(XElement element, string name) =>
        element.Attribute("class")?.Value
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(type => FromRule("." + type, name) ?? FromRule(element.Name.LocalName + "." + type, name))
            .LastOrDefault(value => value != null);

    private string? FromRule(string selector, string name) =>
        rules.TryGetValue(selector, out var set) ? set.GetValueOrDefault(name) : null;

    private static Dictionary<string, string> Declarations(string text)
    {
        var set = new Dictionary<string, string>();
        foreach (var part in text.Split(';'))
        {
            var colon = part.IndexOf(':');
            if (colon > 0)
                set[part[..colon].Trim()] = part[(colon + 1)..].Replace("!important", "").Trim();
        }
        return set;
    }
}
