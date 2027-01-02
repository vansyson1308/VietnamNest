using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Orders;

/// <summary>Which leftovers are worth a place on the shelf.</summary>
public sealed record OffcutSettings
{
    public double MinimumSideMm { get; init; } = 150;
    public double MinimumAreaM2 { get; init; } = 0.05;

    /// <summary>Kept clear around every part, for the cut itself and a scorched edge.</summary>
    public double ClearanceMm { get; init; } = 5;

    /// <summary>False proposes rectangles only.</summary>
    public bool AllowLShapes { get; init; } = true;

    public int MaximumPieces { get; init; } = 4;
}

/// <summary>A straight cut that frees a leftover, in sheet coordinates.</summary>
public sealed record FreeingCut(PointD From, PointD To);

/// <summary>A leftover that can be cut free as one usable piece.</summary>
public sealed record OffcutProposal
{
    public required string MaterialId { get; init; }

    /// <summary>As <see cref="CutPart.Color"/>.</summary>
    public string Color { get; init; } = "";

    /// <summary>The <see cref="CutSheet.Number"/> it comes from.</summary>
    public required int SheetNumber { get; init; }

    /// <summary>A rectangle, or an L of six corners, where it lies on the sheet.</summary>
    public required Region OnSheet { get; init; }

    /// <summary>The cuts that free it; the sheet's own edges are not among them.</summary>
    public IReadOnlyList<FreeingCut> Cuts { get; init; } = [];

    /// <summary>Its share of a full sheet's price; zero when the material has none.</summary>
    public long ValueVnd { get; init; }

    public bool IsRectangle => OnSheet.Paths is [{ Count: 4 }];
    public double AreaM2 => OnSheet.Area / 1e6;

    /// <summary>The piece on its own, bounds starting at (0, 0).</summary>
    public Region Shape => OnSheet.Move(-OnSheet.MinX, -OnSheet.MinY);
}

/// <summary>
/// Finds the leftovers of a cut sheet that are worth keeping: the largest rectangle each time, or an L
/// at a corner of the sheet when that saves clearly more. Nothing is proposed that a part touches.
/// </summary>
public static class OffcutPlanner
{
    // An L is harder to store and to nest on, so it has to save this much more than a rectangle.
    private const double LGain = 1.15;
    private const double ProbeMm = 0.05;

    public static IReadOnlyList<OffcutProposal> Propose(CutPlan plan, PriceBook prices,
        OffcutSettings? settings = null) =>
        plan.Sheets.SelectMany(sheet => Propose(sheet, prices, settings)).ToList();

    /// <summary>An uncut sheet gives nothing: it goes back to the stack whole.</summary>
    public static IReadOnlyList<OffcutProposal> Propose(CutSheet sheet, PriceBook prices,
        OffcutSettings? settings = null)
    {
        if (sheet.Parts.Count == 0)
            return [];
        settings ??= new OffcutSettings();
        var grid = FreeGrid.Of(sheet, settings.ClearanceMm);
        var kept = new List<Region>();
        while (kept.Count < settings.MaximumPieces && Largest(grid, settings) is { } cells)
        {
            grid.Block(cells);
            kept.Add(grid.ToRegion(cells));
        }
        var material = prices.Material(sheet.Stock.MaterialId);
        return kept.Select((shape, index) => new OffcutProposal
        {
            MaterialId = sheet.Stock.MaterialId,
            Color = sheet.Stock.Color,
            SheetNumber = sheet.Number,
            OnSheet = shape,
            Cuts = CutsAround(shape, sheet, kept.Take(index)),
            ValueVnd = material is null ? 0 : SheetPricing.ValueOf(material, shape.Area),
        }).ToList();
    }

    /// <summary>The best piece left, or null when nothing is big enough.</summary>
    private static CellShape? Largest(FreeGrid grid, OffcutSettings settings)
    {
        var least = new CellLimits(grid, settings.MinimumSideMm);
        var rectangle = grid.LargestRectangle(least);
        var corner = settings.AllowLShapes ? grid.LargestL(least) : null;
        var best = corner is not null && grid.AreaOf(corner) > LGain * (rectangle is null ? 0 : grid.AreaOf(rectangle))
            ? corner
            : rectangle;
        return best is not null && grid.AreaOf(best) >= settings.MinimumAreaM2 * 1e6 ? best : null;
    }

    private static List<FreeingCut> CutsAround(Region shape, CutSheet sheet, IEnumerable<Region> alreadyFree)
    {
        var outline = sheet.Stock.Outline
            ?? Region.Rectangle(0, 0, sheet.Stock.LengthMm, sheet.Stock.WidthMm);
        var free = alreadyFree.ToList();
        var path = shape.Paths[0];
        var cuts = new List<FreeingCut>();
        for (var i = 0; i < path.Count; i++)
        {
            var (from, to) = (path[i], path[(i + 1) % path.Count]);
            var beyond = JustOutside(from, to);
            if (outline.Contains(beyond.x, beyond.y) && !free.Any(piece => piece.Contains(beyond.x, beyond.y)))
                cuts.Add(new FreeingCut(from, to));
        }
        return cuts;
    }

    /// <summary>A point right of the middle of an edge, which is outside on a counter-clockwise boundary.</summary>
    private static PointD JustOutside(PointD from, PointD to)
    {
        var (dx, dy) = (to.x - from.x, to.y - from.y);
        var scale = ProbeMm / Math.Sqrt(dx * dx + dy * dy);
        return new PointD((from.x + to.x) / 2 + dy * scale, (from.y + to.y) / 2 - dx * scale);
    }
}
