using Clipper2Lib;
using VietnamNest.Shop.Cutting;

namespace VietnamNest.Shop.Signs;

/// <summary>
/// Single-stroke capitals, digits and the hyphen for marking parts. Each letter is drawn on a grid 4 wide
/// and 6 high; "06,26" is a line from the top left corner to the middle of the top.
/// </summary>
public static class EngravedText
{
    private const double GridHeight = 6;
    private const double GridWidth = 4;
    private const double Advance = 5.5;

    private static readonly Dictionary<char, string> Strokes = new()
    {
        ['A'] = "00,26,40|12,32",
        ['B'] = "00,06,36,45,44,33,03|33,42,41,30,00",
        ['C'] = "45,36,16,05,01,10,30,41",
        ['D'] = "00,06,26,44,42,20,00",
        ['E'] = "46,06,00,40|03,33",
        ['F'] = "46,06,00|03,33",
        ['G'] = "45,36,16,05,01,10,30,41,43,23",
        ['H'] = "00,06|40,46|03,43",
        ['I'] = "10,30|20,26|16,36",
        ['J'] = "46,41,30,10,01",
        ['K'] = "00,06|46,03,40",
        ['L'] = "06,00,40",
        ['M'] = "00,06,23,46,40",
        ['N'] = "00,06,40,46",
        ['O'] = "10,01,05,16,36,45,41,30,10",
        ['P'] = "00,06,36,45,44,33,03",
        ['Q'] = "10,01,05,16,36,45,41,30,10|22,40",
        ['R'] = "00,06,36,45,44,33,03|23,40",
        ['S'] = "45,36,16,05,04,13,33,42,41,30,10,01",
        ['T'] = "06,46|20,26",
        ['U'] = "06,01,10,30,41,46",
        ['V'] = "06,20,46",
        ['W'] = "06,10,23,30,46",
        ['X'] = "00,46|06,40",
        ['Y'] = "06,23,46|23,20",
        ['Z'] = "06,46,00,40",
        ['0'] = "10,01,05,16,36,45,41,30,10|01,45",
        ['1'] = "15,26,20|10,30",
        ['2'] = "05,16,36,45,44,00,40",
        ['3'] = "05,16,36,45,44,33,42,41,30,10,01|13,33",
        ['4'] = "30,36,02,42",
        ['5'] = "46,06,03,33,42,41,30,10,01",
        ['6'] = "45,36,16,05,01,10,30,41,42,33,03",
        ['7'] = "06,46,10",
        ['8'] = "13,04,05,16,36,45,44,33,13,02,01,10,30,41,42,33",
        ['9'] = "01,10,30,41,45,36,16,05,04,13,43",
        ['-'] = "13,33",
    };

    public static double WidthOf(string text, double height) =>
        text.Length == 0 ? 0 : ((text.Length - 1) * Advance + GridWidth) * height / GridHeight;

    /// <summary>The strokes of a text centered on a point and turned. Other characters leave a space.</summary>
    public static IReadOnlyList<MarkPath> Draw(string text, double centerX, double centerY, double height,
        double radians = 0)
    {
        var scale = height / GridHeight;
        var (sin, cos) = Math.SinCos(radians);
        var left = -WidthOf(text, height) / 2;
        var marks = new List<MarkPath>();
        for (var i = 0; i < text.Length; i++)
        {
            if (!Strokes.TryGetValue(char.ToUpperInvariant(text[i]), out var strokes))
                continue;
            var start = left + i * Advance * scale;
            marks.AddRange(strokes.Split('|').Select(stroke =>
                new MarkPath(new PathD(stroke.Split(',').Select(point => OnPart(point, start))), false)));
        }
        return marks;

        PointD OnPart(string point, double start)
        {
            var (x, y) = (start + (point[0] - '0') * scale, (point[1] - '0') * scale - height / 2);
            return new PointD(centerX + x * cos - y * sin, centerY + x * sin + y * cos);
        }
    }
}
