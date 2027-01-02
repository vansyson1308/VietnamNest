using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>
/// Lays modules in one piece of a letter. Rows along the strokes come first, as a worker would lay them;
/// then modules are added, and moved where that helps, until no point that should be lit is too far away.
/// </summary>
internal sealed class ModulePlacer
{
    private const double CornerBend = 0.95;
    private const double AnyBend = double.MaxValue;

    // With more than this share still dark the strokes are too narrow, and moving one module among many
    // will not save them.
    private const double MostWorthMoving = 0.25;
    private const int FewModules = 3;

    // In a small piece the place of the first module decides whether the others still fit.
    private const int MostToStartOver = 4;
    private const int StartsTried = 12;

    // Share of the pitch between the middle and the chord of a bend where a module sits best.
    private static readonly double[] ChordShares = [0.5, 0.3, 0.8, 0];

    private static readonly double[] Turns =
        [.. new[] { 0, 15, -15, 30, -30, 45, -45, 60, -60, 75, -75, 90 }.Select(d => d * Math.PI / 180)];

    private readonly StrokeMap map;
    private readonly ModuleFit fit;
    private readonly LightTargets targets;
    private readonly Func<double, double, double> depthAt;
    private readonly double lattice;
    private readonly List<OrientedBox> modules = [];
    private readonly NearbyGrid moduleGrid;
    private readonly Dictionary<(int, int), List<OrientedBox>> spots = [];
    private double clearance;

    private ModulePlacer(StrokeMap map, ModuleFit fit)
    {
        this.map = map;
        this.fit = fit;
        depthAt = map.Field.At;
        clearance = fit.Clearance;
        targets = new LightTargets(map, fit.Pitch);
        moduleGrid = new NearbyGrid(2 * fit.Pitch);
        lattice = Math.Max(fit.Pitch / 12, map.Field.Step);
    }

    // Modules are spread by their middles, but a face only looks dark far from every LED of a module.
    private List<(double X, double Y)> DarkPoints()
    {
        var half = fit.Length * ModuleFit.LedSpanShare / 2;
        return targets.DarkOnes().Where(target => !targets.IsOnOutline(target) && !IsNearLeds(target, half))
            .Select(target => targets[target]).ToList();
    }

    private bool IsNearLeds(int target, double half)
    {
        var (point, reach) = (targets[target], targets.ReachOf(target));
        return moduleGrid.Around(point.X, point.Y, reach + half)
            .Any(near => modules[near].DistanceToAxis(point.X, point.Y, half) <= reach);
    }

    private List<(double X, double Y)> DimTips() => targets.DarkOnes().Where(targets.IsOnOutline)
        .Select(target => targets[target])
        .Where(IsFarFromBodies).ToList();

    private bool IsFarFromBodies((double X, double Y) point)
    {
        var most = ModuleFit.FurthestShare * fit.Pitch;
        return !moduleGrid.Around(point.X, point.Y, most + fit.Length)
            .Any(near => modules[near].DistanceTo(point.X, point.Y) <= most);
    }

    private double ClosestCenters => ModuleFit.ClosestShare * 1.001 * fit.Pitch;

    public static ModulePlacement Place(StrokeMap map, ModuleFit fit)
    {
        var placer = new ModulePlacer(map, fit);
        if (2 * map.Field.Deepest >= fit.NarrowestStroke)
        {
            placer.Run();
            placer.TryOtherStarts();
            placer.LightTips();
            placer.LightGaps();
        }
        var isTight = placer.modules.Any(module => !map.Field.Edges.Clears(module, fit.Clearance));
        return new ModulePlacement(placer.modules, placer.DarkPoints(), isTight)
        {
            DimTips = placer.DimTips(),
        };
    }

    private void Run()
    {
        LayRows(CornerBend);
        LayRows(AnyBend);
        Repair();
        if (targets.DarkCount == 0 || fit.TightClearance >= fit.Clearance)
            return;
        clearance = fit.TightClearance;
        spots.Clear();
        LayRows(AnyBend);
        Repair();
    }

    private void TryOtherStarts()
    {
        if (modules.Count is 0 or > MostToStartOver || DarkPoints().Count == 0)
            return;
        var laid = modules.ToList();
        var spotsToStart = AllSpots();
        var tries = Math.Min(StartsTried, spotsToStart.Count);
        for (var i = 0; i < tries; i++)
        {
            Restore([spotsToStart[i * spotsToStart.Count / tries]]);
            FillDark();
            if (DarkPoints().Count == 0)
                return;
        }
        Restore(laid);
    }

    // Every way a module fits into the piece, from one end of it to the other.
    private List<OrientedBox> AllSpots()
    {
        var (columns, rows) = ((int)(map.Field.Edges.Width / 2 / lattice), (int)(map.Field.Edges.Height / 2 / lattice));
        var places =
            from row in Enumerable.Range(-rows, 2 * rows + 1)
            from column in Enumerable.Range(-columns, 2 * columns + 1)
            select SpotsAt(column, row);
        return [.. places.SelectMany(boxes => boxes)];
    }

    // Rows stop short of corners and pointed ends; a module more, or one moved, reaches most of them.
    private void LightTips()
    {
        if (DarkPoints().Count > 0)
            return;
        targets.AddOutline(new OrientedBox(0, 0, 0, fit.Length, fit.Width).Reach);
        var laid = modules.ToList();
        Restore(laid);
        Repair();
        // A tip is not worth a dark spot in the middle of a stroke.
        if (DarkPoints().Count == 0)
            return;
        Restore(laid);
        FillDark();
    }

    // In a wide stroke the edge and the middle can both be lit, and a spot between them not.
    private void LightGaps()
    {
        if (DarkPoints().Count > 0)
            return;
        var gaps = LightTargets.PointsInsideEdge(map.Field, fit.Pitch).Where(IsFarFromBodies).ToList();
        if (gaps.Count == 0)
            return;
        targets.AddToOutline(gaps);
        Restore(modules);
        FillDark();
    }

    private void LayRows(double mostBend)
    {
        var strokes = map.Lines.Where(line => line.Points.Count > 1)
            .OrderByDescending(line => line.IsClosed).ThenByDescending(line => line.Length);
        foreach (var stroke in strokes)
        {
            var rows = RowCount(stroke.WidthAtRank(0.6), stroke.WidthAtRank(0.2));
            var aside = rows == 1 ? 0 : stroke.WidthAtRank(0.5) / 2 / rows;
            foreach (var track in StrokeTrack.Rows(stroke, rows, map.Field.Step))
                LayAlong(track, aside, mostBend);
        }
    }

    private int RowCount(double width, double narrowPart)
    {
        var byWidth = width <= 2 * fit.RowWidth ? 1 : (int)Math.Ceiling(width / fit.RowWidth - 1e-9) - 1;
        var byPitch = (int)Math.Ceiling(width / fit.Pitch) + 1;
        var closest = Math.Max((ModuleFit.ClosestShare + 0.01) * fit.Pitch, fit.Width + fit.Gap);
        return Math.Max(1, Math.Min(Math.Min(byWidth, byPitch), (int)(narrowPart / closest)));
    }

    private void LayAlong(StrokeTrack track, double aside, double mostBend)
    {
        var steps = Math.Max(1, (int)Math.Round(track.Length / Math.Max(fit.Length / 25, track.Length / 2000)));
        var open = new bool[steps + 1];
        for (var i = 0; i <= steps; i++)
            open[i] = FindSpot(track, track.Length * i / steps, mostBend) is not null;
        if (track.IsClosed && open.All(isOpen => isOpen))
        {
            LayRound(track, mostBend);
            return;
        }
        var step = track.Length / steps;
        foreach (var (first, last) in OpenRuns(open, track.IsClosed))
            LayRun(track, first * step, last * step, aside, mostBend);
    }

    private void LayRound(StrokeTrack track, double mostBend)
    {
        var closest = Math.Max(ClosestCenters, fit.Length + fit.Gap);
        var most = (int)(track.Length / (1.01 * closest));
        var count = Math.Max(1, Math.Min(most, (int)Math.Ceiling(track.Length / (1.15 * fit.Pitch))));
        for (var i = 0; i < count; i++)
            TryAdd(track, track.Length * (i + 0.5) / count, mostBend, onlyIfDark: false);
    }

    private static List<(int First, int Last)> OpenRuns(bool[] open, bool closed)
    {
        // On a ring the last sample repeats the first, and counting starts at a blocked one.
        var count = closed ? open.Length - 1 : open.Length;
        var shift = closed ? Array.IndexOf(open, false) : 0;
        var runs = new List<(int, int)>();
        for (var i = 0; i < count; i++)
        {
            if (!open[(i + shift) % count])
                continue;
            var last = i;
            while (last + 1 < count && open[(last + 1 + shift) % count])
                last++;
            runs.Add((i + shift, last + shift));
            i = last;
        }
        return runs;
    }

    // Spreads modules evenly over a free stretch, ends included.
    private void LayRun(StrokeTrack track, double from, double to, double aside, double mostBend)
    {
        var length = to - from;
        var closest = 1.005 * Math.Max(ClosestCenters, fit.Length + fit.Gap);
        var middle = (from + to) / 2;
        if (length < 0.5 * fit.Pitch)
        {
            if (!TryAdd(track, middle, mostBend, onlyIfDark: true) && !TryAdd(track, from, mostBend, onlyIfDark: true))
                TryAdd(track, to, mostBend, onlyIfDark: true);
            return;
        }
        var furthest = FurthestInRow(aside);
        var gaps = (int)Math.Ceiling(length / Math.Min(1.2 * fit.Pitch, furthest));
        while (gaps > 1 && length / gaps < closest)
            gaps--;
        if (length / gaps < closest)
        {
            TryAdd(track, middle, mostBend, onlyIfDark: false);
            return;
        }
        var spacing = Math.Min(length / gaps, furthest);
        var start = from + (length - spacing * gaps) / 2;
        for (var i = 0; i <= gaps; i++)
            TryAdd(track, start + spacing * i, mostBend, onlyIfDark: false);
    }

    // Halfway between two modules of a row, the far side of the row must still be lit.
    private double FurthestInRow(double aside)
    {
        var along = Math.Max(0.1 * fit.Pitch * fit.Pitch, targets.Reach * targets.Reach - aside * aside);
        return Math.Min(1.45 * fit.Pitch, 1.94 * Math.Sqrt(along));
    }

    private bool TryAdd(StrokeTrack track, double distance, double mostBend, bool onlyIfDark)
    {
        if (FindSpot(track, distance, mostBend) is not { } spot)
            return false;
        if ((onlyIfDark || mostBend == AnyBend) && !targets.HasDarkNear(spot))
            return false;
        Add(spot);
        return true;
    }

    // The module lies along the chord of the track, between the chord and the track's middle.
    private OrientedBox? FindSpot(StrokeTrack track, double distance, double mostBend)
    {
        var half = fit.Length / 2;
        if (mostBend != AnyBend && BendUnder(track, distance, 0.8 * half) > mostBend)
            return null;
        var (from, to, middle) = (track.At(distance - half), track.At(distance + half), track.At(distance));
        var radians = Math.Atan2(to.Y - from.Y, to.X - from.X);
        var (chordX, chordY) = ((from.X + to.X) / 2 - middle.X, (from.Y + to.Y) / 2 - middle.Y);
        foreach (var share in ChordShares)
        {
            var box = BoxAt(middle.X + chordX * share, middle.Y + chordY * share, radians);
            if (Clears(box) && IsFree(box))
                return box;
            if (Math.Abs(chordX) + Math.Abs(chordY) < 0.004 * fit.Length)
                break;
        }
        return null;
    }

    private static double BendUnder(StrokeTrack track, double distance, double half)
    {
        var inner = 0.6875 * half;
        var into = Heading(track.At(distance - half), track.At(distance - inner));
        var outOf = Heading(track.At(distance + inner), track.At(distance + half));
        var turn = Math.Abs(into - outOf);
        return Math.Min(turn, 2 * Math.PI - turn);
    }

    private static double Heading(StrokePoint from, StrokePoint to) => Math.Atan2(to.Y - from.Y, to.X - from.X);

    private OrientedBox BoxAt(double x, double y, double radians) => new(x, y, radians, fit.Length, fit.Width);

    private bool Clears(in OrientedBox box)
    {
        var toEdge = map.Field.At(box.X, box.Y);
        if (toEdge < fit.Width / 2 + clearance - 0.01 * fit.Pitch)
            return false;
        return toEdge >= box.Reach + clearance + map.Field.Step
            || (CornersSeemClear(box) && map.Field.Edges.Clears(box, clearance));
    }

    // A quick look at the corners turns most bad directions down before the exact check.
    private bool CornersSeemClear(in OrientedBox box)
    {
        var least = clearance - 0.75 * map.Field.Step;
        return box.CornersAreAll(depthAt, least);
    }

    private bool IsFree(in OrientedBox box)
    {
        var bodies = 2 * box.Reach + 2 * fit.Gap;
        foreach (var near in moduleGrid.Around(box.X, box.Y, Math.Max(bodies, ClosestCenters)))
        {
            var module = modules[near];
            var (dx, dy) = (module.X - box.X, module.Y - box.Y);
            var squared = dx * dx + dy * dy;
            if (squared < ClosestCenters * ClosestCenters)
                return false;
            if (squared < bodies * bodies && box.IsWithin(module, fit.Gap))
                return false;
        }
        return true;
    }

    private void Add(OrientedBox box)
    {
        moduleGrid.Add(modules.Count, box.X, box.Y);
        modules.Add(box);
        targets.Light(box);
    }

    private void Repair()
    {
        FillDark();
        if (modules.Count > FewModules && targets.DarkCount > MostWorthMoving * targets.Count)
            return;
        for (var attempt = 0; attempt < 6 && targets.DarkCount > 0; attempt++)
            TryMoveOneNear(targets.DarkPointAt(attempt * 0.38 % 1));
    }

    private void FillDark()
    {
        // A module only lights, and only blocks: a target passed once needs no second look.
        var from = 0;
        while (targets.NextDark(from) is { } dark)
        {
            from = dark;
            if (BestSpotFor(dark) is { } spot)
                Add(spot);
            if (targets.IsDark(dark))
                from++;
        }
    }

    // Takes one neighbor away, lights the dark point first, then fills again; undone when nothing is gained.
    private void TryMoveOneNear(int dark)
    {
        var at = targets[dark];
        var before = (Modules: modules.ToList(), Dark: targets.DarkCount);
        var neighbors = before.Modules
            .Where(module => Square(module.X - at.X) + Square(module.Y - at.Y) < Square(1.8 * fit.Pitch))
            .OrderBy(module => Square(module.X - at.X) + Square(module.Y - at.Y))
            .Take(4);
        foreach (var neighbor in neighbors.ToList())
        {
            Restore(before.Modules.Where(module => module.X != neighbor.X || module.Y != neighbor.Y));
            if (BestSpotFor(dark) is { } spot)
            {
                Add(spot);
                FillDark();
                if (targets.DarkCount < before.Dark)
                    return;
            }
            Restore(before.Modules);
        }
    }

    private void Restore(IEnumerable<OrientedBox> boxes)
    {
        var kept = boxes.ToList();
        modules.Clear();
        moduleGrid.Clear();
        targets.Reset();
        kept.ForEach(Add);
    }

    // The free spot in reach of a dark point that lights the most others with it.
    private OrientedBox? BestSpotFor(int dark)
    {
        var at = targets[dark];
        var reach = targets.ReachOf(dark);
        List<int>? nearby = null;
        OrientedBox? best = null;
        var bestValue = 0.0;
        var (fromColumn, toColumn) = LatticeRange(at.X - map.Field.Center.x, reach);
        var (fromRow, toRow) = LatticeRange(at.Y - map.Field.Center.y, reach);
        for (var row = fromRow; row <= toRow; row++)
        {
            for (var column = fromColumn; column <= toColumn; column++)
            {
                var (x, y) = LatticePoint(column, row);
                if (Square(x - at.X) + Square(y - at.Y) > reach * reach)
                    continue;
                if (FirstFree(SpotsAt(column, row), dark) is not { } box)
                    continue;
                nearby ??= targets.DarkWithin(at.X, at.Y, reach + targets.LongestReach);
                var lit = nearby.Count(target => targets.Lights(box, target));
                var value = lit + 0.3 * Math.Min(1, map.Field.At(x, y) / fit.Pitch);
                if (value > bestValue)
                    (best, bestValue) = (box, value);
            }
        }
        return best;
    }

    // Counted from the middle of the piece, so a mark and its mirror image are treated alike.
    private (double X, double Y) LatticePoint(int column, int row) =>
        (map.Field.Center.x + column * lattice, map.Field.Center.y + row * lattice);

    private (int From, int To) LatticeRange(double middle, double reach) =>
        ((int)Math.Ceiling((middle - reach) / lattice), (int)Math.Floor((middle + reach) / lattice));

    private OrientedBox? FirstFree(List<OrientedBox> boxes, int dark)
    {
        foreach (var box in boxes)
        {
            if (targets.Lights(box, dark) && IsFree(box))
                return box;
        }
        return null;
    }

    // Every way a module clears the walls at a lattice point, kept because the walls never move.
    private List<OrientedBox> SpotsAt(int column, int row)
    {
        if (spots.TryGetValue((column, row), out var known))
            return known;
        var (x, y) = LatticePoint(column, row);
        var boxes = new List<OrientedBox>();
        if (map.Field.At(x, y) >= fit.Width / 2 + clearance)
            boxes.AddRange(DirectionsAt(x, y).Select(radians => BoxAt(x, y, radians)).Where(box => Clears(box)));
        return spots[(column, row)] = boxes;
    }

    // Along the nearest edge first; far from every edge, level with the sign.
    private IEnumerable<double> DirectionsAt(double x, double y)
    {
        var field = map.Field;
        var along = field.DirectionAt(field.NodeNear(x, y));
        var turned = Turns.Select(turn => along + turn);
        return field.At(x, y) > fit.Pitch ? turned.Prepend(Math.PI / 2).Prepend(0) : turned;
    }

    private static double Square(double value) => value * value;
}

/// <summary>Where the modules went, and the points they leave too dark.</summary>
/// <param name="IsTight">True when a stroke was too narrow to keep every module the usual way from the sides.</param>
internal sealed record ModulePlacement(
    IReadOnlyList<OrientedBox> Modules, IReadOnlyList<(double X, double Y)> DarkPoints, bool IsTight)
{
    public static ModulePlacement None { get; } = new([], [], false);

    /// <summary>Corners and pointed ends no module could be brought close to. They look a little darker.</summary>
    public IReadOnlyList<(double X, double Y)> DimTips { get; init; } = [];
}
