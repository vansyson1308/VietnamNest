using System.Globalization;
using System.Text;
using Clipper2Lib;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>
/// Writes a router program from the few commands NcStudio, Mach3 and RichAuto all read the same way:
/// G00 and G01 in absolute millimeters, one spindle start and one stop. No arcs, comments, line numbers
/// or tool changes, because those differ between the three.
/// </summary>
internal sealed class RouterProgram
{
    private const double ShortestRampLoop = 1;

    private readonly RouterSettings settings;
    private readonly StringBuilder text = new();
    private readonly double top;
    private readonly double depthPerPass;
    private double lastFeed = double.NaN;
    private bool isLifted;

    public RouterProgram(RouterSettings settings)
    {
        this.settings = settings;
        top = settings.Zero == RouterZero.TableTop ? settings.ThicknessMm : 0;
        depthPerPass = (settings.ThicknessMm + settings.ThroughMm) / settings.PassCount;
        Line("G90 G21 G17");
        Line("G54");
        Line($"M03 S{settings.SpindleRpm.ToString(CultureInfo.InvariantCulture)}");
        Lift();
    }

    /// <summary>The smallest and largest X and Y the program goes to while it works.</summary>
    public RectD Reach { get; private set; } = new(double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);

    public bool IsEmpty => Reach.left > Reach.right;

    public string Finish()
    {
        Lift();
        Line("M05");
        Line("G00 X0.000 Y0.000");
        Line("M30");
        return text.ToString();
    }

    /// <summary>Scratches a line into the surface.</summary>
    public void Mark(IReadOnlyList<PointD> points, bool closed)
    {
        if (points.Count < 2)
            return;
        MoveOver(points[0]);
        Plunge(top - settings.MarkDepthMm);
        foreach (var point in closed ? points.Skip(1).Append(points[0]) : points.Skip(1))
            Cut(point);
        Lift();
    }

    /// <summary>
    /// Cuts a closed path through the sheet in passes. Each pass slopes down along the path, and the
    /// slope the last one leaves is cut level at the end.
    /// </summary>
    /// <returns>Whether tabs hold the piece; a short path has no room for them.</returns>
    public bool CutThrough(PathD path, bool withTabs)
    {
        var loop = new Loop(path);
        var ramp = loop.Length < ShortestRampLoop ? 0 : Math.Min(settings.RampMm, loop.Length);
        var tabs = withTabs ? TabsOn(loop, ramp) : [];
        MoveOver(loop.At(0));
        Plunge(top);
        var depth = top;
        for (var pass = 1; pass <= settings.PassCount; pass++)
        {
            var next = top - pass * depthPerPass;
            Slope(loop, ramp, depth, next);
            Follow(loop, ramp, loop.Length, next, tabs);
            depth = next;
        }
        if (ramp > 0)
            Follow(loop, 0, ramp, depth, []);
        Lift();
        return tabs.Count > 0;
    }

    private void Slope(Loop loop, double ramp, double from, double to)
    {
        if (ramp == 0)
        {
            Plunge(to);
            return;
        }
        foreach (var (point, at) in loop.Between(0, ramp))
            Move(point, from + (to - from) * at / ramp, settings.PlungeMmPerMinute);
    }

    private void Follow(Loop loop, double from, double to, double z, IReadOnlyList<(double Start, double End)> tabs)
    {
        var tabTop = top - settings.ThicknessMm + settings.TabHeightMm;
        var at = from;
        foreach (var tab in z < tabTop ? tabs : [])
        {
            CutAlong(loop, at, tab.Start);
            Line($"G01 Z{Number(tabTop)}{Feed(settings.FeedMmPerMinute)}");
            CutAlong(loop, tab.Start, tab.End);
            Plunge(z);
            at = tab.End;
        }
        CutAlong(loop, at, to);
    }

    private void CutAlong(Loop loop, double from, double to)
    {
        foreach (var (point, _) in loop.Between(from, to))
            Cut(point);
    }

    /// <summary>Evenly spread stretches wide enough that the bridge left between the cuts has its full width.</summary>
    private List<(double Start, double End)> TabsOn(Loop loop, double ramp)
    {
        var width = settings.TabWidthMm + settings.ToolDiameterMm;
        var room = loop.Length - ramp;
        var count = Math.Min(settings.TabsPerPart, (int)(room / (3 * width)));
        return Enumerable.Range(0, count)
            .Select(i => ramp + room * (i + 0.5) / count)
            .Select(middle => (middle - width / 2, middle + width / 2))
            .ToList();
    }

    private void MoveOver(PointD point)
    {
        Touch(point);
        Line($"G00 X{Number(point.x)} Y{Number(point.y)}");
    }

    private void Lift()
    {
        if (!isLifted)
            Line($"G00 Z{Number(top + settings.SafeHeightMm)}");
        isLifted = true;
    }

    private void Plunge(double z)
    {
        isLifted = false;
        Line($"G01 Z{Number(z)}{Feed(settings.PlungeMmPerMinute)}");
    }

    private void Cut(PointD point)
    {
        Touch(point);
        Line($"G01 X{Number(point.x)} Y{Number(point.y)}{Feed(settings.FeedMmPerMinute)}");
    }

    private void Move(PointD point, double z, double feed)
    {
        Touch(point);
        Line($"G01 X{Number(point.x)} Y{Number(point.y)} Z{Number(z)}{Feed(feed)}");
    }

    private string Feed(double feed)
    {
        if (feed == lastFeed)
            return "";
        lastFeed = feed;
        return $" F{feed.ToString("0", CultureInfo.InvariantCulture)}";
    }

    private void Touch(PointD point) => Reach = new RectD(Math.Min(Reach.left, point.x), Math.Min(Reach.top, point.y),
        Math.Max(Reach.right, point.x), Math.Max(Reach.bottom, point.y));

    private void Line(string line) => text.Append(line).Append("\r\n");

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 3);
        return (rounded == 0 ? 0 : rounded).ToString("0.000", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A closed path measured along its length, started in the middle of its longest edge so the mark
    /// where the bit goes in is not on a corner.
    /// </summary>
    private sealed class Loop
    {
        private readonly List<PointD> points = [];
        private readonly List<double> lengths = [0];

        public Loop(PathD path)
        {
            var longest = Enumerable.Range(0, path.Count)
                .MaxBy(i => Segments.Distance(path[i], path[(i + 1) % path.Count]));
            points.Add(Segments.Between(path[longest], path[(longest + 1) % path.Count], 0.5));
            points.AddRange(Enumerable.Range(1, path.Count).Select(i => path[(longest + i) % path.Count]));
            points.Add(points[0]);
            for (var i = 1; i < points.Count; i++)
                lengths.Add(lengths[^1] + Segments.Distance(points[i - 1], points[i]));
        }

        public double Length => lengths[^1];

        public PointD At(double length)
        {
            var i = 1;
            while (i < lengths.Count - 1 && lengths[i] < length)
                i++;
            var edge = lengths[i] - lengths[i - 1];
            return edge == 0 ? points[i] : Segments.Between(points[i - 1], points[i], (length - lengths[i - 1]) / edge);
        }

        /// <summary>The corners after one length up to another, and the point at that length.</summary>
        public IEnumerable<(PointD Point, double Length)> Between(double from, double to)
        {
            for (var i = 1; i < points.Count; i++)
            {
                if (lengths[i] > from + 1e-6 && lengths[i] < to - 1e-6)
                    yield return (points[i], lengths[i]);
            }
            if (to > from)
                yield return (At(to), to);
        }
    }
}
