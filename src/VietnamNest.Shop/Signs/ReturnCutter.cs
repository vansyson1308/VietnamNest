using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Lays out the side walls: one strip along every boundary of every piece.</summary>
internal static class ReturnCutter
{
    /// <summary>
    /// The walls of one piece, for every place it is used, and the strips to cut when they come from sheet.
    /// </summary>
    public static (List<ReturnStrip> Strips, List<CutPart> Parts) Cut(PieceGroup group, SignContext context)
    {
        var sides = context.Sides!;
        var strips = new List<ReturnStrip>();
        var parts = new List<CutPart>();
        var number = 0;
        foreach (var (wall, path) in WallsOf(group.Shape))
        {
            var sections = StripUnroller.Unroll(path, sides.ThicknessMm, sides.LongestMm);
            for (var i = 0; i < sections.Count; i++)
            {
                var detail = sections.Count == 1 ? wall : $"{wall}, đoạn {i + 1}/{sections.Count}";
                strips.AddRange(group.Uses.Select(use => new ReturnStrip
                {
                    Name = $"{PartNames.OfPart("Thành", use)}, {detail}",
                    Glyph = use.Glyph,
                    LengthMm = sections[i].LengthMm,
                    HeightMm = context.DepthMm,
                    JoinMm = sections[i].JoinMm,
                    Bends = sections[i].Bends,
                }));
                number++;
                if (sides.SheetMaterialId is { } sheet)
                    parts.Add(Part(group, context, sheet, $"{group.Code}-T{number}", detail, sections[i]));
            }
        }
        return (strips, parts);
    }

    private static IEnumerable<(string Wall, PathD Path)> WallsOf(Region shape)
    {
        var outer = shape.Paths.Where(path => Clipper.Area(path) > 0);
        var counters = shape.Paths.Where(path => Clipper.Area(path) < 0).ToList();
        return outer.Select(path => ("vòng ngoài", path))
            .Concat(counters.Select((path, i) => (counters.Count == 1 ? "lòng chữ" : $"lòng chữ {i + 1}", path)));
    }

    // Drawn as seen from inside the letter, so the marks end up hidden: that turns left and right around.
    private static CutPart Part(PieceGroup group, SignContext context, string sheet, string code, string detail,
        FlatStrip strip)
    {
        var height = context.DepthMm;
        var bends = strip.Bends.Select(bend => strip.LengthMm - bend.AtMm).Order().ToList();
        var marks = bends.Select(at => new MarkPath([new PointD(at, 0), new PointD(at, height)], false)).ToList();
        marks.AddRange(Code(code, strip.LengthMm, height, bends));
        return new CutPart
        {
            Id = code,
            Name = PartNames.OfPart("Thành", group, detail),
            Shape = Region.Rectangle(0, 0, strip.LengthMm, height),
            Marks = marks,
            Quantity = group.Uses.Count,
            MaterialId = sheet,
            MayTurn = context.Prices.Material(sheet)?.PartsMayTurn ?? true,
        };
    }

    // In the longest stretch without a bend.
    private static IReadOnlyList<MarkPath> Code(string code, double length, double height, List<double> bends)
    {
        List<double> ends = [0, .. bends, length];
        var (from, to) = ends.Zip(ends.Skip(1)).MaxBy(stretch => stretch.Second - stretch.First);
        var text = Math.Min(8, height / 3);
        return EngravedText.WidthOf(code, text) + 4 <= to - from
            ? EngravedText.Draw(code, (from + to) / 2, height / 2, text)
            : [];
    }
}
