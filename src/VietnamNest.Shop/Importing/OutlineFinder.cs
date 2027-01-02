using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Joins loose lines into closed outlines. Lines meeting at a point are a graph; once dead ends are set
/// aside, each area the remaining lines enclose is one outline. Two parts that share an edge drawn only
/// once both come out whole.
/// </summary>
internal sealed class OutlineFinder(ImportSettings settings, List<FileIssue> issues)
{
    private const double SamePoint = LineCleaner.SamePoint;

    private readonly List<PointD> nodes = [];
    private readonly List<List<int>> edgesAt = [];
    private readonly List<Edge> edges = [];

    /// <summary>A piece between two nodes; gone once it is set aside.</summary>
    private sealed class Edge(int from, int to, int group, bool isCurve)
    {
        public int From { get; } = from;
        public int To { get; } = to;
        public int Group { get; } = group;
        public bool IsCurve { get; } = isCurve;
        public bool Gone { get; set; }

        public int Other(int node) => node == From ? To : From;
    }

    public List<Loop> Loops { get; } = [];

    /// <summary>Lines left over, each with its group.</summary>
    public List<(PathD Points, int Group)> Open { get; } = [];

    public void Run(List<Loop> closed, List<Piece> pieces)
    {
        if (pieces.Count == 0)
        {
            Loops.AddRange(closed);
            return;
        }

        var loose = new List<Piece>(pieces);
        var untouched = OpenTouched(closed, loose);
        Build(SplitWhereTouched(loose));
        JoinGaps();
        SetAsideDeadEnds();
        while (FindAreas() is { Count: > 0 } bridges)
        {
            SetAside(bridges);
            SetAsideDeadEnds();
        }
        ReportSplits(closed.Except(untouched));
        Loops.InsertRange(0, untouched);
    }

    private void ReportSplits(IEnumerable<Loop> opened)
    {
        foreach (var whole in opened)
        {
            if (Loops.Any(loop => Math.Abs(loop.Area - whole.Area) <= 0.001 * whole.Area))
                continue;
            issues.Add(new FileIssue(IssueKind.SplitsPart, NoticeLevel.Warning,
                "Có nét nối từ cạnh này sang cạnh kia, cắt chi tiết thành nhiều miếng. "
                + "Nếu đó là đường chấn hoặc nét khắc thì để nó ở lớp khác.", whole.Center.x, whole.Center.y));
        }
    }

    // Loose lines that reach a closed outline at two places share its edge, so it joins the graph.
    private List<Loop> OpenTouched(List<Loop> closed, List<Piece> loose)
    {
        if (closed.Count == 0)
            return closed;
        var ends = FreeEnds(loose);
        var sides = new List<Piece>();
        var owner = new List<int>();
        for (var i = 0; i < closed.Count; i++)
        {
            foreach (var side in LineCleaner.Sides(closed[i]))
            {
                sides.Add(side);
                owner.Add(i);
            }
        }

        var grid = LineCleaner.Grid(sides);
        var near = new List<int>();
        var touches = new int[closed.Count];
        foreach (var end in ends)
        {
            grid.Near(end, end, SamePoint, near);
            var touched = near.Where(i => Geo.DistanceToSegment(end, sides[i].A, sides[i].B) <= SamePoint);
            foreach (var loop in touched.Select(i => owner[i]).Distinct())
                touches[loop]++;
        }

        var untouched = new List<Loop>();
        for (var i = 0; i < closed.Count; i++)
        {
            if (touches[i] < 2)
                untouched.Add(closed[i]);
            else
                loose.AddRange(LineCleaner.Sides(closed[i]));
        }
        return untouched;
    }

    private static List<PointD> FreeEnds(List<Piece> pieces)
    {
        var points = new PointIndex(SamePoint);
        var uses = new List<int>();
        foreach (var piece in pieces)
        {
            foreach (var end in new[] { piece.A, piece.B })
            {
                var index = points.Find(end);
                if (index == uses.Count)
                    uses.Add(0);
                uses[index]++;
            }
        }
        return Enumerable.Range(0, uses.Count).Where(i => uses[i] == 1).Select(i => points.Points[i]).ToList();
    }

    // A line that ends in the middle of another meets it there.
    private static List<Piece> SplitWhereTouched(List<Piece> pieces)
    {
        var grid = LineCleaner.Grid(pieces);
        var near = new List<int>();
        var cuts = new Dictionary<int, List<PointD>>();
        foreach (var end in pieces.SelectMany(piece => new[] { piece.A, piece.B }))
        {
            grid.Near(end, end, SamePoint, near);
            foreach (var i in near)
            {
                var piece = pieces[i];
                if (Geo.Distance(end, piece.A) <= SamePoint || Geo.Distance(end, piece.B) <= SamePoint
                    || Geo.DistanceToSegment(end, piece.A, piece.B) > SamePoint / 2)
                    continue;
                if (!cuts.TryGetValue(i, out var at))
                    cuts.Add(i, at = []);
                at.Add(end);
            }
        }

        var split = new List<Piece>(pieces.Count + cuts.Count);
        for (var i = 0; i < pieces.Count; i++)
        {
            if (!cuts.TryGetValue(i, out var at))
            {
                split.Add(pieces[i]);
                continue;
            }
            var start = pieces[i].A;
            foreach (var cut in at.OrderBy(cut => Geo.Distance(cut, pieces[i].A)).Append(pieces[i].B))
            {
                split.Add(pieces[i] with { A = start, B = cut });
                start = cut;
            }
        }
        return split;
    }

    private void Build(List<Piece> pieces)
    {
        var points = new PointIndex(SamePoint);
        foreach (var piece in pieces)
            Connect(points.Find(piece.A), points.Find(piece.B), piece.Group, piece.IsCurve);
        nodes.AddRange(points.Points);
        while (edgesAt.Count < nodes.Count)
            edgesAt.Add([]);
    }

    private void Connect(int from, int to, int group, bool isCurve)
    {
        if (from == to)
            return;
        while (edgesAt.Count <= Math.Max(from, to))
            edgesAt.Add([]);
        edgesAt[from].Add(edges.Count);
        edgesAt[to].Add(edges.Count);
        edges.Add(new Edge(from, to, group, isCurve));
    }

    private IEnumerable<Edge> At(int node) => edgesAt[node].Select(i => edges[i]).Where(edge => !edge.Gone);

    private void JoinGaps()
    {
        if (settings.JoinGapMm <= 0)
            return;
        var ends = Enumerable.Range(0, nodes.Count).Where(node => edgesAt[node].Count == 1).ToList();
        var joined = new HashSet<int>();
        foreach (var (a, b, gap) in NearPairs(ends, settings.JoinGapMm).OrderBy(pair => pair.Gap))
        {
            if (joined.Contains(a) || joined.Contains(b) || At(a).Any(edge => edge.Other(a) == b))
                continue;
            joined.Add(a);
            joined.Add(b);
            Join(a, b, gap);
        }
    }

    private List<(int A, int B, double Gap)> NearPairs(List<int> ends, double reach)
    {
        var cells = ends.ToLookup(end => Cell(nodes[end], reach));
        var pairs = new List<(int, int, double)>();
        foreach (var end in ends)
        {
            var (x, y) = Cell(nodes[end], reach);
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    pairs.AddRange(cells[(x + dx, y + dy)]
                        .Where(other => other > end && Geo.Distance(nodes[end], nodes[other]) <= reach)
                        .Select(other => (end, other, Geo.Distance(nodes[end], nodes[other]))));
                }
            }
        }
        return pairs;
    }

    private static (long X, long Y) Cell(PointD point, double size) =>
        ((long)Math.Floor(point.x / size), (long)Math.Floor(point.y / size));

    private void Join(int a, int b, double gap)
    {
        var (first, second) = (At(a).First(), At(b).First());
        var middle = Geo.Middle(nodes[a], nodes[b]);
        issues.Add(new FileIssue(IssueKind.Gap, NoticeLevel.Info, $"Nét hở {gap:0.00} mm đã được nối lại.", middle.x,
            middle.y)
        { Fixed = true, SizeMm = gap });

        // Two straight lines that stop short of, or run past, their corner are brought to it.
        var corner = first.IsCurve || second.IsCurve || first == second
            ? null
            : Geo.LinesMeet(nodes[first.Other(a)], nodes[a], nodes[second.Other(b)], nodes[b]);
        var reach = 3 * settings.JoinGapMm;
        if (corner is { } meet && Geo.Distance(meet, nodes[a]) <= reach && Geo.Distance(meet, nodes[b]) <= reach)
            nodes[a] = nodes[b] = meet;
        Connect(a, b, first.Group, false);
    }

    private void SetAsideDeadEnds()
    {
        var removed = new List<Edge>();
        var waiting = new Stack<int>(Enumerable.Range(0, nodes.Count));
        while (waiting.TryPop(out var node))
        {
            if (At(node).Take(2).ToList() is not [var last])
                continue;
            last.Gone = true;
            removed.Add(last);
            waiting.Push(last.Other(node));
        }
        CollectOpen(removed);
    }

    private void SetAside(List<Edge> bridges)
    {
        foreach (var edge in bridges)
            edge.Gone = true;
        CollectOpen(bridges);
    }

    // Strings the removed edges into lines as long as they run without a fork.
    private void CollectOpen(List<Edge> removed)
    {
        var at = new Dictionary<int, List<Edge>>();
        foreach (var edge in removed)
        {
            foreach (var node in new[] { edge.From, edge.To })
            {
                if (!at.TryGetValue(node, out var list))
                    at.Add(node, list = []);
                list.Add(edge);
            }
        }

        var used = new HashSet<Edge>();
        foreach (var start in at.Keys.OrderBy(node => at[node].Count == 2 ? 1 : 0))
        {
            foreach (var edge in at[start])
            {
                if (used.Contains(edge))
                    continue;
                var path = new PathD { nodes[start] };
                var (node, next) = (start, edge);
                while (next != null && used.Add(next))
                {
                    node = next.Other(node);
                    CurveFlattener.Add(path, nodes[node]);
                    next = at[node].Count == 2 ? at[node].FirstOrDefault(other => !used.Contains(other)) : null;
                }
                if (path.Count > 1)
                    Open.Add((path, edge.Group));
            }
        }
    }

    /// <summary>Adds the outline of every enclosed area, or adds nothing and returns edges that enclose none.</summary>
    private List<Edge> FindAreas()
    {
        var alive = edges.Where(edge => !edge.Gone).ToList();
        var order = new Dictionary<int, List<(Edge Edge, double Angle)>>();
        foreach (var node in alive.SelectMany(edge => new[] { edge.From, edge.To }).Distinct())
        {
            order.Add(node, At(node).Select(edge => (edge, Direction(node, edge))).OrderBy(pair => pair.Item2)
                .ToList());
        }

        // Each edge has an area on both sides; walking with the area on the left visits each side once.
        var areas = new List<(List<(Edge Edge, int From)> Walk, PathD Points)>();
        var sideOf = new Dictionary<(Edge, int), int>();
        foreach (var start in alive.SelectMany(edge => new[] { (edge, edge.From), (edge, edge.To) }))
        {
            if (sideOf.ContainsKey(start))
                continue;
            var walk = new List<(Edge, int)>();
            var step = start;
            while (sideOf.TryAdd(step, areas.Count))
            {
                walk.Add(step);
                step = Next(step, order);
            }
            areas.Add((walk, new PathD(walk.Select(side => nodes[side.Item2]))));
        }

        var bridges = alive.Where(edge => sideOf[(edge, edge.From)] == sideOf[(edge, edge.To)]).ToList();
        if (bridges.Count > 0)
            return bridges;
        foreach (var (walk, points) in areas)
        {
            if (points.Count > 2 && Clipper.Area(points) > 0)
                Loops.Add(ToLoop(walk, points));
        }
        return bridges;
    }

    // At the far end, the next edge clockwise from the way back keeps the same area on the left.
    private static (Edge Edge, int From) Next((Edge Edge, int From) step,
        Dictionary<int, List<(Edge Edge, double Angle)>> order)
    {
        var node = step.Edge.Other(step.From);
        var around = order[node];
        var back = around.FindIndex(pair => pair.Edge == step.Edge);
        return (around[(back - 1 + around.Count) % around.Count].Edge, node);
    }

    private double Direction(int node, Edge edge)
    {
        var away = nodes[edge.Other(node)].Minus(nodes[node]);
        return Math.Atan2(away.y, away.x);
    }

    private static Loop ToLoop(List<(Edge Edge, int From)> walk, PathD points)
    {
        var group = walk.GroupBy(side => side.Edge.Group).MaxBy(side => side.Count())!.Key;
        var clean = new PathD(points.Count);
        foreach (var point in points)
            CurveFlattener.Add(clean, point);
        if (clean.Count > 1 && clean[0].x == clean[^1].x && clean[0].y == clean[^1].y)
            clean.RemoveAt(clean.Count - 1);
        return new Loop(clean, group, walk.Any(side => side.Edge.IsCurve));
    }
}

/// <summary>Gives points that lie within a distance of each other the same number.</summary>
internal sealed class PointIndex(double same)
{
    private readonly Dictionary<(long, long), List<int>> cells = [];

    public List<PointD> Points { get; } = [];

    /// <summary>The number of the point; a new one is the last in <see cref="Points"/>.</summary>
    public int Find(PointD point)
    {
        var (x, y) = ((long)Math.Floor(point.x / same), (long)Math.Floor(point.y / same));
        var nearest = -1;
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (!cells.TryGetValue((x + dx, y + dy), out var list))
                    continue;
                foreach (var i in list)
                {
                    var distance = Geo.Distance(Points[i], point);
                    if (distance <= same && (nearest < 0 || distance < Geo.Distance(Points[nearest], point)))
                        nearest = i;
                }
            }
        }
        if (nearest >= 0)
            return nearest;
        if (!cells.TryGetValue((x, y), out var own))
            cells.Add((x, y), own = []);
        own.Add(Points.Count);
        Points.Add(point);
        return Points.Count - 1;
    }
}
