namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>
/// Turns a skeleton into strokes as a worker sees them: straight through a crossing, broken at a corner.
/// </summary>
internal sealed class StrokeTracer
{
    private const int NoJunction = -1;

    // Cosine between two directions that still count as one stroke going on.
    private const double StraightOn = -0.85;

    private readonly DistanceField field;
    private readonly StrokeSkeleton skeleton;
    private readonly Dictionary<int, List<int>> links;
    private readonly HashSet<(int, int)> walked = [];

    private StrokeTracer(DistanceField field, StrokeSkeleton skeleton)
    {
        this.field = field;
        this.skeleton = skeleton;
        links = skeleton.Nodes.ToDictionary(node => node, skeleton.LinksOf);
    }

    private sealed record Chain(List<int> Nodes)
    {
        public int Start { get; set; } = NoJunction;
        public int End { get; set; } = NoJunction;
        public bool IsClosed { get; init; }
        public bool IsLink => !IsClosed && Start != NoJunction && End != NoJunction && Start != End;
    }

    private sealed record Branch(List<StrokePoint> Points, int Start, int End, bool IsClosed);

    private readonly record struct BranchEnd(Branch Branch, bool AtEnd)
    {
        public int Junction => AtEnd ? Branch.End : Branch.Start;

        /// <summary>The junction at the branch's other end.</summary>
        public int FarJunction => AtEnd ? Branch.Start : Branch.End;
    }

    public static IReadOnlyList<StrokeLine> Trace(DistanceField field, StrokeSkeleton skeleton) =>
        new StrokeTracer(field, skeleton).Trace();

    private List<StrokeLine> Trace()
    {
        var branches = MergeCloseJunctions(FindChains())
            .Select(chain => new Branch(chain.Nodes.Select(Center).ToList(), chain.Start, chain.End, chain.IsClosed))
            .ToList();
        JoinStraightOn(branches);
        return branches.SelectMany(branch => StrokeCorners.Split(branch.Points, branch.IsClosed,
            branch.Start == NoJunction, branch.End == NoJunction, field.Step)).ToList();
    }

    private List<Chain> FindChains()
    {
        var chains = new List<Chain>();
        foreach (var node in skeleton.Nodes.Where(node => links[node].Count != 2))
        {
            if (links[node].Count == 0)
                chains.Add(new Chain([node]));
            foreach (var next in links[node].Where(next => !walked.Contains(Step(node, next))))
                chains.Add(OpenChain(Walk(node, next)));
        }
        foreach (var node in skeleton.Nodes.Where(node => links[node].Count == 2))
        {
            if (!walked.Contains(Step(node, links[node][0])))
                chains.Add(new Chain(Ring(Walk(node, links[node][0]))) { IsClosed = true });
        }
        return chains;
    }

    private Chain OpenChain(List<int> nodes) => new(nodes)
    {
        Start = links[nodes[0]].Count > 1 ? nodes[0] : NoJunction,
        End = links[nodes[^1]].Count > 1 ? nodes[^1] : NoJunction,
    };

    private static List<int> Ring(List<int> nodes)
    {
        if (nodes[^1] == nodes[0])
            nodes.RemoveAt(nodes.Count - 1);
        return nodes;
    }

    private List<int> Walk(int from, int to)
    {
        var nodes = new List<int> { from, to };
        walked.Add(Step(from, to));
        while (links[to].Count == 2 && to != nodes[0])
        {
            var next = links[to][0] == from ? links[to][1] : links[to][0];
            if (!walked.Add(Step(to, next)))
                break;
            (from, to) = (to, next);
            nodes.Add(to);
        }
        return nodes;
    }

    private static (int, int) Step(int a, int b) => a < b ? (a, b) : (b, a);

    // One crossing of wide strokes can show as two junctions a little apart.
    private List<Chain> MergeCloseJunctions(List<Chain> chains)
    {
        var merged = new Dictionary<int, int>();
        var kept = new List<Chain>();
        foreach (var chain in chains)
        {
            if (!chain.IsLink || chain.Nodes.Count * field.Step >= 0.35 * field[chain.Start])
            {
                kept.Add(chain);
                continue;
            }
            var (a, b) = (Resolve(merged, chain.Start), Resolve(merged, chain.End));
            if (a != b)
                merged[a] = b;
        }
        foreach (var chain in kept)
            (chain.Start, chain.End) = (Resolve(merged, chain.Start), Resolve(merged, chain.End));
        return kept;
    }

    private static int Resolve(Dictionary<int, int> merged, int junction)
    {
        while (merged.TryGetValue(junction, out var into))
            junction = into;
        return junction;
    }

    // Moves a node from the grid onto the middle of its stroke and measures the stroke there.
    private StrokePoint Center(int node)
    {
        var at = field.PositionOf(node);
        var foot = field.NearestEdge(node).Nearest(at.x, at.y);
        var (dx, dy) = (at.x - foot.X, at.y - foot.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0)
            return new StrokePoint(at.x, at.y, field[node]);
        var (stepX, stepY) = (2 * field.Step * dx / length, 2 * field.Step * dy / length);
        var beyond = field.At(at.x + stepX, at.y + stepY);
        var before = field.At(at.x - stepX, at.y - stepY);
        var shift = Math.Clamp((beyond - before) / 2, -field.Step, field.Step) / (2 * field.Step);
        var half = Math.Clamp((beyond + before) / 2 + 2 * field.Step, field[node], field[node] + field.Step);
        return new StrokePoint(at.x + stepX * shift, at.y + stepY * shift, half);
    }

    private void JoinStraightOn(List<Branch> branches)
    {
        while (FindStraightestPair(branches) is (var a, var b))
        {
            branches.Remove(a.Branch);
            branches.Remove(b.Branch);
            branches.Add(a.Branch == b.Branch ? Close(a.Branch) : Join(a, b));
        }
    }

    private (BranchEnd, BranchEnd)? FindStraightestPair(List<Branch> branches)
    {
        var ends = branches
            .SelectMany(branch => new[] { new BranchEnd(branch, false), new BranchEnd(branch, true) })
            .Where(end => !end.Branch.IsClosed && end.Junction != NoJunction);
        (BranchEnd, BranchEnd)? best = null;
        var bestCosine = StraightOn;
        foreach (var junction in ends.GroupBy(end => end.Junction))
        {
            var meeting = junction.Select(end => (End: end, Direction: DirectionAt(end))).ToList();
            for (var i = 0; i < meeting.Count; i++)
            {
                for (var j = i + 1; j < meeting.Count; j++)
                {
                    var (u, v) = (meeting[i].Direction, meeting[j].Direction);
                    var cosine = u.X * v.X + u.Y * v.Y;
                    if (cosine < bestCosine)
                        (bestCosine, best) = (cosine, (meeting[i].End, meeting[j].End));
                }
            }
        }
        return best;
    }

    // The way a branch leaves its junction, read a little away from it where the line has settled.
    private (double X, double Y) DirectionAt(BranchEnd end)
    {
        var points = end.Branch.Points;
        var (first, step) = end.AtEnd ? (points.Count - 1, -1) : (0, 1);
        var reach = 1.2 * Math.Max(points[first].HalfWidth, 3 * field.Step);
        var (index, gone) = (first, 0.0);
        while (index + step >= 0 && index + step < points.Count && gone < reach)
        {
            gone += points[index].DistanceTo(points[index + step]);
            index += step;
        }
        var near = points[(first + index) / 2];
        var far = points[index];
        var length = Math.Max(near.DistanceTo(far), 1e-9);
        return ((far.X - near.X) / length, (far.Y - near.Y) / length);
    }

    private Branch Join(BranchEnd a, BranchEnd b)
    {
        var (before, after) = (a.Branch.Points, b.Branch.Points);
        if (!a.AtEnd)
            before.Reverse();
        if (b.AtEnd)
            after.Reverse();
        return new Branch(StrokeCorners.Bridge(before, after, field.Step), a.FarJunction, b.FarJunction, false);
    }

    private Branch Close(Branch branch) =>
        new(StrokeCorners.CloseRing(branch.Points, field.Step), NoJunction, NoJunction, true);
}
