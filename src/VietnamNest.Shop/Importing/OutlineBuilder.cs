using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Importing;

/// <summary>How one SVG or PDF path is painted.</summary>
internal readonly record struct PathStyle(string Layer, string Color, bool Dashed, bool Filled, bool Stroked,
    bool EvenOdd);

/// <summary>Collects the drawing steps SVG and PDF share and turns them into chords on the page.</summary>
internal sealed class OutlineBuilder(CurveFlattener curves, Affine map)
{
    private readonly List<(PathD Points, bool Closed, bool Curved)> parts = [];
    private PathD current = [];
    private bool curved;

    /// <summary>The pen, before the map.</summary>
    public PointD Pen { get; private set; }

    public PointD Start { get; private set; }
    public bool IsEmpty => parts.Count == 0 && current.Count < 2;

    /// <summary>Every part so far on the page.</summary>
    public IEnumerable<PathD> Traced => parts.Select(part => part.Points).Append(current);

    public void MoveTo(PointD point)
    {
        End(false);
        Pen = Start = point;
    }

    public void LineTo(PointD point)
    {
        Begin();
        CurveFlattener.Add(current, map.Apply(point));
        Pen = point;
    }

    public void CurveTo(PointD first, PointD second, PointD end)
    {
        Begin();
        curves.Cubic(current, map.Apply(Pen), map.Apply(first), map.Apply(second), map.Apply(end));
        curved = true;
        Pen = end;
    }

    public void QuadraticTo(PointD control, PointD end) =>
        CurveTo(Pen.Plus(control.Minus(Pen).Times(2.0 / 3)), end.Plus(control.Minus(end).Times(2.0 / 3)), end);

    /// <summary>SVG's arc by its two ends (SVG 2, appendix B.2.4).</summary>
    public void ArcTo(double rx, double ry, double turn, bool large, bool sweep, PointD end)
    {
        (rx, ry) = (Math.Abs(rx), Math.Abs(ry));
        if (rx == 0 || ry == 0 || Geo.Distance(Pen, end) == 0)
        {
            LineTo(end);
            return;
        }

        var (sin, cos) = Math.SinCos(turn);
        var half = Pen.Minus(end).Times(0.5);
        var (x, y) = (cos * half.x + sin * half.y, -sin * half.x + cos * half.y);
        var reach = x * x / (rx * rx) + y * y / (ry * ry);
        if (reach > 1)
            (rx, ry) = (rx * Math.Sqrt(reach), ry * Math.Sqrt(reach));

        var below = rx * rx * y * y + ry * ry * x * x;
        var factor = Math.Sqrt(Math.Max(0, (rx * rx * ry * ry - below) / below)) * (large == sweep ? -1 : 1);
        var (centerX, centerY) = (factor * rx * y / ry, -factor * ry * x / rx);
        var center = new PointD(cos * centerX - sin * centerY, sin * centerX + cos * centerY)
            .Plus(Geo.Middle(Pen, end));
        var from = Math.Atan2((y - centerY) / ry, (x - centerX) / rx);
        var to = Math.Atan2((-y - centerY) / ry, (-x - centerX) / rx);
        if (sweep && to < from)
            to += Math.Tau;
        else if (!sweep && to > from)
            to -= Math.Tau;

        Begin();
        curves.Ellipse(current, map.Apply(center), map.Direct(rx * cos, rx * sin), map.Direct(-ry * sin, ry * cos),
            from, to);
        current[^1] = map.Apply(end);
        curved = true;
        Pen = end;
    }

    public void Ellipse(PointD center, double rx, double ry)
    {
        End(false);
        if (rx > 0 && ry > 0)
            parts.Add((curves.Ring(map.Apply(center), map.Direct(rx, 0), map.Direct(0, ry)), true, true));
    }

    public void Rectangle(double x, double y, double width, double height, double rx = 0, double ry = 0)
    {
        if (rx <= 0 || ry <= 0)
        {
            MoveTo(new PointD(x, y));
            LineTo(new PointD(x + width, y));
            LineTo(new PointD(x + width, y + height));
            LineTo(new PointD(x, y + height));
            Close();
            return;
        }

        (rx, ry) = (Math.Min(rx, width / 2), Math.Min(ry, height / 2));
        MoveTo(new PointD(x + rx, y));
        LineTo(new PointD(x + width - rx, y));
        ArcTo(rx, ry, 0, false, true, new PointD(x + width, y + ry));
        LineTo(new PointD(x + width, y + height - ry));
        ArcTo(rx, ry, 0, false, true, new PointD(x + width - rx, y + height));
        LineTo(new PointD(x + rx, y + height));
        ArcTo(rx, ry, 0, false, true, new PointD(x, y + height - ry));
        LineTo(new PointD(x, y + ry));
        ArcTo(rx, ry, 0, false, true, new PointD(x + rx, y));
        Close();
    }

    public void Close()
    {
        End(true);
        Pen = Start;
    }

    /// <summary>
    /// The parts as paths. An area made of several outlines becomes what the eye sees: letters drawn
    /// as overlapping strokes come out as one outline.
    /// </summary>
    public IEnumerable<DrawnPath> Finish(PathStyle style)
    {
        End(false);
        var isArea = style.Filled && !style.Stroked;
        if (isArea)
            parts.RemoveAll(part => part.Points.Count < 3);
        if (isArea && parts.Count > 1)
        {
            var anyCurve = parts.Any(part => part.Curved);
            var seen = Region.From(new PathsD(parts.Select(part => part.Points)),
                style.EvenOdd ? FillRule.EvenOdd : FillRule.NonZero);
            return seen.Paths.Select(path => Make(path, true, anyCurve));
        }
        return parts.Select(part => Make(part.Points, part.Closed || isArea, part.Curved));

        DrawnPath Make(PathD points, bool closed, bool isCurve) => new(points, closed, style.Layer, style.Color)
        {
            IsCurve = isCurve,
            FromFill = isArea,
            IsDashed = style.Dashed,
        };
    }

    private void Begin()
    {
        if (current.Count == 0)
            current.Add(map.Apply(Pen));
    }

    private void End(bool closed)
    {
        // A closing step back to the start would leave the first point twice.
        if (closed && current.Count > 1 && Geo.Distance(current[0], current[^1]) < 1e-9)
            current.RemoveAt(current.Count - 1);
        if (current.Count > 1)
            parts.Add((current, closed, curved));
        current = [];
        curved = false;
    }
}
