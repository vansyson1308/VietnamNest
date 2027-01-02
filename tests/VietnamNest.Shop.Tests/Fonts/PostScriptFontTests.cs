using System.Globalization;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Fonts;

/// <summary>PostScript outlines, from small fonts whose shapes are known beforehand.</summary>
public class PostScriptFontTests
{
    private const string Block = "500 hlineto 700 vlineto -500 hlineto endchar";

    private static readonly Dictionary<string, byte[]> Operators = new()
    {
        ["hstem"] = [1],
        ["vstem"] = [3],
        ["vmoveto"] = [4],
        ["rlineto"] = [5],
        ["hlineto"] = [6],
        ["vlineto"] = [7],
        ["rrcurveto"] = [8],
        ["callsubr"] = [10],
        ["return"] = [11],
        ["endchar"] = [14],
        ["hstemhm"] = [18],
        ["hintmask"] = [19],
        ["cntrmask"] = [20],
        ["rmoveto"] = [21],
        ["hmoveto"] = [22],
        ["vstemhm"] = [23],
        ["rcurveline"] = [24],
        ["rlinecurve"] = [25],
        ["vvcurveto"] = [26],
        ["hhcurveto"] = [27],
        ["callgsubr"] = [29],
        ["vhcurveto"] = [30],
        ["hvcurveto"] = [31],
        ["div"] = [12, 12],
        ["add"] = [12, 10],
        ["roll"] = [12, 30],
        ["exch"] = [12, 28],
        ["hflex"] = [12, 34],
        ["flex"] = [12, 35],
        ["hflex1"] = [12, 36],
        ["flex1"] = [12, 37],
    };

    // Each pair draws the same shape, the second with the plainest operators only.
    [Theory]
    [InlineData("100 0 rmoveto 50 60 vlineto hlineto -60 vlineto endchar",
        "100 0 rmoveto 0 50 rlineto 60 0 rlineto 0 -60 rlineto endchar")]
    [InlineData("0 hmoveto 55 45 45 55 55 -45 45 -55 -55 -45 -45 -55 -55 45 -45 55 hvcurveto endchar",
        "0 0 rmoveto 55 0 45 45 0 55 rrcurveto 0 55 -45 45 -55 0 rrcurveto "
            + "-55 0 -45 -45 0 -55 rrcurveto 0 -55 45 -45 55 0 rrcurveto endchar")]
    [InlineData("0 hmoveto 55 45 45 55 7 vhcurveto 20 -90 rlineto endchar",
        "0 0 rmoveto 0 55 45 45 55 7 rrcurveto 20 -90 rlineto endchar")]
    [InlineData("0 hmoveto 5 10 20 30 40 11 21 31 41 vvcurveto 200 0 rlineto endchar",
        "0 0 rmoveto 5 10 20 30 0 40 rrcurveto 0 11 21 31 0 41 rrcurveto 200 0 rlineto endchar")]
    [InlineData("0 hmoveto 5 10 20 30 40 11 21 31 41 hhcurveto 0 200 rlineto endchar",
        "0 0 rmoveto 10 5 20 30 40 0 rrcurveto 11 0 21 31 41 0 rrcurveto 0 200 rlineto endchar")]
    [InlineData("0 hmoveto 10 50 20 30 40 -10 100 20 rcurveline endchar",
        "0 0 rmoveto 10 50 20 30 40 -10 rrcurveto 100 20 rlineto endchar")]
    [InlineData("0 hmoveto 100 20 10 50 20 30 40 -10 rlinecurve endchar",
        "0 0 rmoveto 100 20 rlineto 10 50 20 30 40 -10 rrcurveto endchar")]
    [InlineData("0 hmoveto 30 40 8 30 25 45 35 hflex -50 300 rlineto endchar",
        "0 0 rmoveto 30 0 40 8 30 0 rrcurveto 25 0 45 -8 35 0 rrcurveto -50 300 rlineto endchar")]
    [InlineData("0 hmoveto 30 1 40 8 30 2 25 3 45 -8 35 -6 50 flex -50 300 rlineto endchar",
        "0 0 rmoveto 30 1 40 8 30 2 rrcurveto 25 3 45 -8 35 -6 rrcurveto -50 300 rlineto endchar")]
    [InlineData("0 hmoveto 30 1 40 8 30 25 45 -4 35 hflex1 -50 300 rlineto endchar",
        "0 0 rmoveto 30 1 40 8 30 0 rrcurveto 25 0 45 -4 35 -5 rrcurveto -50 300 rlineto endchar")]
    [InlineData("0 hmoveto 30 1 40 8 30 2 25 3 45 -8 35 flex1 -50 300 rlineto endchar",
        "0 0 rmoveto 30 1 40 8 30 2 rrcurveto 25 3 45 -8 35 -6 rrcurveto -50 300 rlineto endchar")]
    [InlineData("0 hmoveto 1 30 8 40 2 30 3 25 -8 45 35 flex1 300 -50 rlineto endchar",
        "0 0 rmoveto 1 30 8 40 2 30 rrcurveto 3 25 -8 45 -6 35 rrcurveto 300 -50 rlineto endchar")]
    // Width first, hints with a mask, then the same block.
    [InlineData("77 10 20 30 40 hstemhm 50 60 70 80 90 5 100 5 110 5 120 5 130 5 hintmask:8000 0 hmoveto " + Block,
        "0 0 rmoveto " + Block)]
    [InlineData("77 0 hmoveto 250 250 add hlineto 1400 2 div vlineto -500 hlineto endchar", "0 0 rmoveto " + Block)]
    public void Outline_DrawsEveryOperator(string program, string plain)
    {
        var (shape, expected) = (Draw(program), Draw(plain));
        Assert.True(expected.Area > 100);
        Assert.Equal(expected.Area, shape.Area, 3);
        Assert.Equal(0, expected.Subtract(shape).Area + shape.Subtract(expected).Area, 3);
    }

    [Fact]
    public void Outline_DrawsARoundCircle()
    {
        // The usual four-curve circle of radius 100.
        var circle = Draw("100 0 rmoveto 55.2285 44.7715 44.7715 55.2285 55.2285 -44.7715 44.7715 -55.2285 "
            + "-55.2285 -44.7715 -44.7715 -55.2285 -55.2285 44.7715 -44.7715 55.2285 hvcurveto endchar");
        Assert.InRange(circle.Area / (Math.PI * 10000), 0.999, 1.001);
        Assert.Equal(200, circle.Height, 1);
    }

    [Fact]
    public void Outline_CallsSharedAndOwnSubroutines()
    {
        // One subroutine list each: number 0 is called as -107.
        var font = PostScriptFont.Plain(["endchar", "0 hmoveto -107 callsubr -107 callgsubr endchar"],
            own: ["500 hlineto return"], shared: ["700 vlineto -500 hlineto return"]);
        Assert.Equal(350_000, font.Outline(1).ToRegion().Area, 3);
    }

    [Fact]
    public void Outline_PutsAnAccentOnALetterTheOldWay()
    {
        // Codes 65 and 194 are A and acute, which the charset names 34 and 125.
        var font = PostScriptFont.Plain(
            ["endchar", "0 hmoveto " + Block, "10 0 rmoveto 100 hlineto 50 vlineto -100 hlineto endchar",
                "200 800 65 194 endchar"],
            names: [34, 125, 171]);
        var shape = font.Outline(3).ToRegion();
        Assert.Equal(355_000, shape.Area, 3);
        Assert.Equal((210.0, 850.0), (shape.Pieces().MinBy(piece => piece.Area)!.MinX, shape.MaxY));
    }

    [Fact]
    public void Outline_OfACharacterKeyedFont_UsesEachGroupsSubroutines()
    {
        var font = PostScriptFont.CharacterKeyed(
            ["endchar", "0 hmoveto -107 callsubr endchar", "0 hmoveto -107 callsubr endchar"],
            groups: [0, 0, 1],
            own: ["100 hlineto 100 vlineto -100 hlineto return", "300 hlineto 100 vlineto -300 hlineto return"]);
        Assert.Equal(10_000, font.Outline(1).ToRegion().Area, 3);
        Assert.Equal(30_000, font.Outline(2).ToRegion().Area, 3);
    }

    /// <summary>A font with many operators and both kinds of subroutine, for damaging.</summary>
    internal static byte[] EveryCurveFont() => PostScriptFont.Bytes(
        ["endchar", "0 hmoveto " + Block,
            "77 10 20 30 40 hstemhm 50 60 hintmask:80 0 hmoveto 30 40 8 30 25 45 35 hflex "
                + "-107 callsubr -107 callgsubr endchar"],
        ["500 hlineto 1 2 3 3 1 roll rlineto return"], ["700 vlineto -500 hlineto return"], null, null);

    private static Region Draw(string program) =>
        PostScriptFont.Plain(["endchar", program]).Outline(1).ToRegion(0.001);

    private static byte[] Assemble(string program)
    {
        var bytes = new FontBytes();
        foreach (var word in program.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = word.Split(':');
            if (Operators.TryGetValue(parts[0], out var code))
                bytes.Add(code).Add(parts.Length > 1 ? Convert.FromHexString(parts[1]) : []);
            else if (word.Contains('.'))
                bytes.U8(255).U32((long)Math.Round(double.Parse(word, CultureInfo.InvariantCulture) * 65536));
            else
                bytes.U8(28).U16(int.Parse(word, CultureInfo.InvariantCulture));
        }
        return bytes.ToArray();
    }

    /// <summary>Builds the "CFF " table, whose first dictionary holds offsets to everything after it.</summary>
    private static class PostScriptFont
    {
        private const int Charset = 15;
        private const int CharStrings = 17;
        private const int Private = 18;
        private const int Subroutines = 19;

        public static FontFile Plain(
            string[] glyphs, string[]? own = null, string[]? shared = null, int[]? names = null) =>
            FontFile.Read(new MemoryStream(Bytes(glyphs, own ?? [], shared ?? [], names, null)));

        public static FontFile CharacterKeyed(string[] glyphs, int[] groups, string[] own) =>
            FontFile.Read(new MemoryStream(Bytes(glyphs, own, [], null, groups)));

        public static byte[] Bytes(string[] glyphs, string[] own, string[] shared, int[]? names, int[]? groups)
        {
            var builder = new TestFontBuilder();
            for (var i = 2; i < glyphs.Length; i++)
                builder.AddGlyph([], 600);
            return builder.Table("CFF ", Table(glyphs, own, shared, names, groups)).Build();
        }

        private static byte[] Table(string[] glyphs, string[] own, string[] shared, int[]? names, int[]? groups)
        {
            var start = new FontBytes().U8(1, 0, 4, 4).Add(Index([[65]])).ToArray();
            var middle = new FontBytes().Add(Index([])).Add(Index(shared.Select(Assemble))).ToArray();
            // The dictionary is the same length whatever the offsets are, so one without them measures it.
            var bodyAt = start.Length + Top(0, names, groups).Length + middle.Length;
            var (top, body) = Body(bodyAt, glyphs, own, names, groups);
            return [.. start, .. top, .. middle, .. body];
        }

        private static (byte[] Top, byte[] Body) Body(
            int at, string[] glyphs, string[] own, int[]? names, int[]? groups)
        {
            var body = new FontBytes().Add(Index(glyphs.Select(Assemble)));
            var offsets = new List<(int Key, int[] Values)> { (CharStrings, [at]) };
            if (names is not null)
            {
                offsets.Add((Charset, [at + body.Length]));
                body.U8(0).U16(names);
            }
            if (groups is null)
            {
                offsets.Add((Private, [PrivateSize, at + body.Length]));
                body.Add(PrivateWith(own));
                return (Top(offsets), body.ToArray());
            }
            var fonts = new List<byte[]>();
            foreach (var routine in own)
            {
                fonts.Add(Dictionary([(Private, [PrivateSize, at + body.Length])]));
                body.Add(PrivateWith([routine]));
            }
            offsets.Insert(0, (1230, [1, 2, 0]));
            offsets.Add((1236, [at + body.Length]));
            body.Add(Index(fonts));
            offsets.Add((1237, [at + body.Length]));
            body.U8(0).U8(groups);
            return (Top(offsets), body.ToArray());
        }

        private static int PrivateSize => Dictionary([(Subroutines, [0])]).Length;

        private static byte[] PrivateWith(string[] own) =>
            [.. Dictionary([(Subroutines, [PrivateSize])]), .. Index(own.Select(Assemble))];

        private static byte[] Top(int at, int[]? names, int[]? groups) =>
            Body(at, ["endchar"], groups is null ? [] : ["return", "return"], names, groups).Top;

        private static byte[] Top(List<(int Key, int[] Values)> entries) => Index([Dictionary(entries)]);

        private static byte[] Dictionary(List<(int Key, int[] Values)> entries)
        {
            var bytes = new FontBytes();
            foreach (var (key, values) in entries)
            {
                foreach (var value in values)
                    bytes.U8(29).U32(value);
                int[] operatorBytes = key >= 1200 ? [12, key - 1200] : [key];
                bytes.U8(operatorBytes);
            }
            return bytes.ToArray();
        }

        private static byte[] Index(IEnumerable<byte[]> items)
        {
            var list = items.ToList();
            var bytes = new FontBytes().U16(list.Count);
            if (list.Count == 0)
                return bytes.ToArray();
            bytes.U8(4).U32(1);
            var end = 1;
            foreach (var item in list)
                bytes.U32(end += item.Length);
            foreach (var item in list)
                bytes.Add(item);
            return bytes.ToArray();
        }
    }
}
