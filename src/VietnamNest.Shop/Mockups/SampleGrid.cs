using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>A line on the picture, always from its upper end to its lower one.</summary>
/// <param name="Direction">1 when it was drawn downward, -1 upward.</param>
internal readonly record struct ScreenEdge(double X, double Top, double Bottom, double Slope, int Direction)
{
    public static ScreenEdge From(PixelPoint a, PixelPoint b)
    {
        var (upper, lower) = a.Y <= b.Y ? (a, b) : (b, a);
        var slope = lower.Y > upper.Y ? (lower.X - upper.X) / (lower.Y - upper.Y) : 0;
        return new ScreenEdge(upper.X, upper.Y, lower.Y, slope, a.Y <= b.Y ? 1 : -1);
    }

    public double At(double y) => X + (y - Top) * Slope;
}

/// <summary>
/// Which surface is in front at sixteen places in every pixel of a few rows. Neighbors share their edges to
/// the bit, so no wall shows through between two surfaces that touch.
/// </summary>
internal sealed class SampleGrid(int left, int width, int rows)
{
    public const int Lines = 8;
    public const int PerLine = 2;
    public const int Empty = 0;

    private const double Step = 1.0 / PerLine;

    // Each line of samples is pushed to the right by another part of a step, so upright edges get as many
    // shades as there are samples.
    private static readonly double[] Push =
        [1 / 32.0, 9 / 32.0, 5 / 32.0, 13 / 32.0, 3 / 32.0, 11 / 32.0, 7 / 32.0, 15 / 32.0];

    private readonly int[] surfaces = new int[width * PerLine * Lines * rows];
    private readonly float[] nearness = new float[width * PerLine * Lines * rows];
    private readonly List<(double X, int Direction)>[] crossings =
        Enumerable.Range(0, Lines * rows).Select(_ => new List<(double, int)>()).ToArray();

    private int top;

    public void Start(int topRow)
    {
        top = topRow;
        Array.Clear(surfaces);
        Array.Clear(nearness);
    }

    /// <summary>Fills an outline, over everything before it.</summary>
    public void Fill(ReadOnlySpan<ScreenEdge> edges, int surface)
    {
        foreach (var edge in edges)
        {
            var (first, last) = LinesOf(edge.Top, edge.Bottom);
            for (var line = first; line <= last; line++)
                crossings[line].Add((edge.At(HeightOf(line)), edge.Direction));
        }
        for (var line = 0; line < crossings.Length; line++)
        {
            if (crossings[line].Count == 0)
                continue;
            FillLine(line, surface);
            crossings[line].Clear();
        }
    }

    /// <summary>
    /// Fills a flat piece with four edges where it is nearer than what is there.
    /// </summary>
    /// <param name="near">One over its distance, as a sum of shares of the pixel's X, Y and 1.</param>
    public void FillWall(ReadOnlySpan<ScreenEdge> edges, int surface, Vector3 near)
    {
        var (upper, lower) = (double.MaxValue, double.MinValue);
        foreach (var edge in edges)
            (upper, lower) = (Math.Min(upper, edge.Top), Math.Max(lower, edge.Bottom));
        var (first, last) = LinesOf(upper, lower);
        for (var line = first; line <= last; line++)
        {
            var y = HeightOf(line);
            var (from, to) = (double.MaxValue, double.MinValue);
            foreach (var edge in edges)
            {
                if (y < edge.Top || y >= edge.Bottom)
                    continue;
                var x = edge.At(y);
                (from, to) = (Math.Min(from, x), Math.Max(to, x));
            }
            if (from < to)
                FillNearer(line, from, to, surface, near);
        }
    }

    /// <summary>The surface at one of the sixteen places of a pixel.</summary>
    public int At(int x, int row, int sample) =>
        surfaces[(row * Lines + sample / PerLine) * width * PerLine + (x - left) * PerLine + sample % PerLine];

    /// <summary>True when one surface, or none, fills the whole pixel.</summary>
    public bool IsEven(int x, int row, out int surface)
    {
        var at = row * Lines * width * PerLine + (x - left) * PerLine;
        surface = surfaces[at];
        for (var line = 0; line < Lines; line++, at += width * PerLine)
        {
            if (surfaces[at] != surface || surfaces[at + 1] != surface)
                return false;
        }
        return true;
    }

    private void FillLine(int line, int surface)
    {
        var found = crossings[line];
        found.Sort((a, b) => a.X.CompareTo(b.X));
        var winding = 0;
        for (var i = 0; i < found.Count - 1; i++)
        {
            winding += found[i].Direction;
            if (winding == 0)
                continue;
            var (from, to) = SamplesOf(line, found[i].X, found[i + 1].X);
            if (from < to)
                surfaces.AsSpan(line * width * PerLine + from, to - from).Fill(surface);
        }
    }

    private void FillNearer(int line, double from, double to, int surface, Vector3 near)
    {
        var (first, end) = SamplesOf(line, from, to);
        var start = line * width * PerLine;
        var value = near.X * (float)(left + Push[line % Lines]) + near.Y * (float)HeightOf(line) + near.Z;
        for (var i = first; i < end; i++)
        {
            var here = value + near.X * (float)Step * i;
            if (here <= nearness[start + i])
                continue;
            nearness[start + i] = here;
            surfaces[start + i] = surface;
        }
    }

    private double HeightOf(int line) => top + (line + 0.5) / Lines;

    private (int First, int Last) LinesOf(double upper, double lower)
    {
        var first = Math.Ceiling(Math.Clamp((upper - top) * Lines - 0.5, 0, crossings.Length));
        var last = Math.Ceiling(Math.Clamp((lower - top) * Lines - 0.5, 0, crossings.Length)) - 1;
        return ((int)first, (int)last);
    }

    private (int First, int End) SamplesOf(int line, double from, double to)
    {
        var start = left + Push[line % Lines];
        return (Index(from), Index(to));

        int Index(double x) => (int)Math.Ceiling(Math.Clamp((x - start) / Step, 0, width * PerLine));
    }
}
