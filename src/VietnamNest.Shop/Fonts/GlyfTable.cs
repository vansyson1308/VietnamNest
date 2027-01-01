using Clipper2Lib;

namespace VietnamNest.Shop.Fonts;

/// <summary>TrueType outlines: quadratic contours, and glyphs built from other glyphs.</summary>
internal sealed class GlyfTable(FontData loca, FontData glyf, bool longOffsets, Func<int, int> leftSideBearing)
{
    private const int DeepestNesting = 8;
    private const int MostPoints = 100_000;
    private const int MostComponents = 1_000;

    private const int OnCurve = 0x01;
    private const int RepeatFlag = 0x08;
    private const int XIsShort = 0x02;
    private const int XIsSameOrPositive = 0x10;
    private const int YIsShort = 0x04;
    private const int YIsSameOrPositive = 0x20;

    [Flags]
    private enum Component
    {
        WideArguments = 0x0001,
        ArgumentsAreOffsets = 0x0002,
        HasScale = 0x0008,
        MoreFollow = 0x0020,
        HasTwoScales = 0x0040,
        HasMatrix = 0x0080,
        UseItsMetrics = 0x0200,
        ScaledOffset = 0x0800,
    }

    private readonly record struct RawPoint(double X, double Y, bool IsOnCurve);

    private sealed class RawGlyph
    {
        public List<RawPoint> Points { get; } = [];

        /// <summary>One past the last point of each contour.</summary>
        public List<int> Ends { get; } = [];

        /// <summary>How far the drawing stands from where its left side bearing wants it.</summary>
        public double? OriginX { get; set; }
    }

    private sealed class Budget
    {
        public int Components { get; set; } = MostComponents;
        public int Points { get; set; } = MostPoints;
    }

    public GlyphOutline Outline(int glyph)
    {
        var raw = Load(glyph, 0, new Budget());
        var builder = new OutlineBuilder();
        var begin = 0;
        foreach (var end in raw.Ends)
        {
            Draw(builder, raw.Points.GetRange(begin, end - begin), raw.OriginX ?? 0);
            begin = end;
        }
        return builder.Build();
    }

    private RawGlyph Load(int glyph, int depth, Budget budget)
    {
        if (depth > DeepestNesting || budget.Components-- <= 0)
            throw FontException.Damaged();
        var (start, end) = longOffsets
            ? (loca.Offset32(4 * glyph), loca.Offset32(4 * glyph + 4))
            : (2 * loca.U16(2 * glyph), 2 * loca.U16(2 * glyph + 2));
        if (start >= end)
            return new RawGlyph();
        var data = glyf.Slice(start, Math.Min(end, glyf.Length) - start);
        var contours = data.I16(0);
        var raw = contours >= 0 ? LoadSimple(data, contours, budget) : LoadComposite(data, depth, budget);
        raw.OriginX ??= data.I16(2) - leftSideBearing(glyph);
        return raw;
    }

    private static RawGlyph LoadSimple(FontData data, int contours, Budget budget)
    {
        var raw = new RawGlyph();
        if (contours == 0)
            return raw;
        var at = 10;
        for (var i = 0; i < contours; i++, at += 2)
        {
            var end = data.U16(at) + 1;
            if (i > 0 && end < raw.Ends[i - 1])
                throw FontException.Damaged();
            raw.Ends.Add(end);
        }
        var count = raw.Ends[^1];
        budget.Points -= count;
        if (budget.Points < 0)
            throw FontException.Damaged();

        at += 2 + data.U16(at);
        var flags = ReadFlags(data, count, ref at);
        var xs = ReadCoordinates(data, flags, XIsShort, XIsSameOrPositive, ref at);
        var ys = ReadCoordinates(data, flags, YIsShort, YIsSameOrPositive, ref at);
        for (var i = 0; i < count; i++)
            raw.Points.Add(new RawPoint(xs[i], ys[i], (flags[i] & OnCurve) != 0));
        return raw;
    }

    private static int[] ReadFlags(FontData data, int count, ref int at)
    {
        var flags = new int[count];
        for (var i = 0; i < count;)
        {
            var flag = data.U8(at++);
            var times = (flag & RepeatFlag) != 0 ? 1 + data.U8(at++) : 1;
            for (; times > 0 && i < count; times--)
                flags[i++] = flag;
        }
        return flags;
    }

    private static int[] ReadCoordinates(FontData data, int[] flags, int isShort, int isSameOrPositive, ref int at)
    {
        var values = new int[flags.Length];
        var value = 0;
        for (var i = 0; i < flags.Length; i++)
        {
            var marked = (flags[i] & isSameOrPositive) != 0;
            if ((flags[i] & isShort) != 0)
            {
                value += marked ? data.U8(at) : -data.U8(at);
                at++;
            }
            else if (!marked)
            {
                value += data.I16(at);
                at += 2;
            }
            values[i] = value;
        }
        return values;
    }

    private RawGlyph LoadComposite(FontData data, int depth, Budget budget)
    {
        var raw = new RawGlyph();
        var at = 10;
        Component flags;
        do
        {
            flags = (Component)data.U16(at);
            var part = Load(data.U16(at + 2), depth + 1, budget);
            at += 4;
            var (first, second) = ReadArguments(data, flags, ref at);
            var (a, b, c, d) = ReadMatrix(data, flags, ref at);
            var turned = part.Points.ConvertAll(p => p with { X = a * p.X + c * p.Y, Y = b * p.X + d * p.Y });
            var (dx, dy) = flags.HasFlag(Component.ArgumentsAreOffsets)
                ? ScaleOffset(flags, first, second, a, b, c, d)
                : MatchPoints(raw.Points, first, turned, second);
            var pointsBefore = raw.Points.Count;
            raw.Points.AddRange(turned.ConvertAll(p => p with { X = p.X + dx, Y = p.Y + dy }));
            raw.Ends.AddRange(part.Ends.ConvertAll(end => end + pointsBefore));
            if (flags.HasFlag(Component.UseItsMetrics))
                raw.OriginX = part.OriginX;
        }
        while (flags.HasFlag(Component.MoreFollow));
        return raw;
    }

    private static (int First, int Second) ReadArguments(FontData data, Component flags, ref int at)
    {
        var wide = flags.HasFlag(Component.WideArguments);
        var signed = flags.HasFlag(Component.ArgumentsAreOffsets);
        var from = at;
        at += wide ? 4 : 2;
        return (wide, signed) switch
        {
            (true, true) => (data.I16(from), data.I16(from + 2)),
            (true, false) => (data.U16(from), data.U16(from + 2)),
            (false, true) => (data.I8(from), data.I8(from + 1)),
            _ => (data.U8(from), data.U8(from + 1)),
        };
    }

    private static (double A, double B, double C, double D) ReadMatrix(FontData data, Component flags, ref int at)
    {
        var from = at;
        if (flags.HasFlag(Component.HasScale))
        {
            at += 2;
            return (Value(0), 0, 0, Value(0));
        }
        if (flags.HasFlag(Component.HasTwoScales))
        {
            at += 4;
            return (Value(0), 0, 0, Value(1));
        }
        if (flags.HasFlag(Component.HasMatrix))
        {
            at += 8;
            return (Value(0), Value(1), Value(2), Value(3));
        }
        return (1, 0, 0, 1);

        double Value(int index) => data.I16(from + 2 * index) / 16384.0;
    }

    private static (double X, double Y) ScaleOffset(
        Component flags, int x, int y, double a, double b, double c, double d) =>
        flags.HasFlag(Component.ScaledOffset)
            ? (x * Math.Sqrt(a * a + b * b), y * Math.Sqrt(c * c + d * d))
            : (x, y);

    private static (double X, double Y) MatchPoints(List<RawPoint> parent, int parentPoint, List<RawPoint> child,
        int childPoint)
    {
        // Points past the last one are the font's spacing points, which a flat outline does not have.
        if (parentPoint >= parent.Count || childPoint >= child.Count)
            return (0, 0);
        return (parent[parentPoint].X - child[childPoint].X, parent[parentPoint].Y - child[childPoint].Y);
    }

    private static void Draw(OutlineBuilder builder, List<RawPoint> contour, double originX)
    {
        if (contour.Count < 2)
            return;
        var first = contour.FindIndex(p => p.IsOnCurve);
        var start = first >= 0 ? At(contour[first]) : Middle(contour[^1], contour[0]);
        builder.MoveTo(start);
        RawPoint? control = null;
        for (var i = 1; i <= contour.Count; i++)
        {
            var point = contour[(Math.Max(first, -1) + i) % contour.Count];
            if (point.IsOnCurve)
                Finish(At(point));
            else
            {
                if (control is { } waiting)
                    Finish(Middle(waiting, point));
                control = point;
            }
        }
        if (control is not null)
            Finish(start);

        void Finish(PointD end)
        {
            if (control is { } bend)
                builder.QuadraticTo(At(bend), end);
            else
                builder.LineTo(end);
            control = null;
        }

        PointD At(RawPoint p) => new(p.X - originX, p.Y);
        PointD Middle(RawPoint p, RawPoint q) => new((p.X + q.X) / 2 - originX, (p.Y + q.Y) / 2);
    }
}
