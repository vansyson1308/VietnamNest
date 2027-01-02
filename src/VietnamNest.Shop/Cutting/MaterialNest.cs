using System.Diagnostics;
using System.Globalization;
using Clipper2Lib;
using OpenNest;
using OpenNest.CNC;
using OpenNest.Engine;
using OpenNest.Engine.Jobs;
using OpenNest.Engine.NestingEngines;
using OpenNest.Geometry;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting;

/// <summary>Lays out the pieces of one material: offcuts first, then new sheets.</summary>
internal sealed class MaterialNest
{
    // The engine's search steps are fixed lengths chosen for inches: a quarter of a millimeter instead of
    // a quarter inch makes it try 25 times as many positions. So it works in inches.
    private const double MmPerUnit = 25.4;

    private const string SearchEngine = "Default";
    private const string QuickEngine = "Rectangles";

    // The stock options an engine weighs on every sheet; more only slow it down.
    private const int MaxOffcutsOffered = 20;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly string materialId;
    private readonly NestSettings settings;
    private readonly IProgress<NestProgressNote>? progress;
    private readonly CancellationToken token;
    private readonly IReadOnlyList<SheetStock> stock;
    private readonly List<Waiting> waiting;
    private readonly List<CutSheet> sheets = [];
    private readonly List<UnplacedPart> unplaced = [];
    private readonly Stopwatch clock = Stopwatch.StartNew();

    public MaterialNest(string materialId, IReadOnlyList<CutPart> parts, IReadOnlyList<SheetStock> stock,
        NestSettings settings, IProgress<NestProgressNote>? progress, CancellationToken token)
    {
        this.materialId = materialId;
        this.settings = settings;
        this.progress = progress;
        this.token = token;
        this.stock = stock.Where(HasRoom)
            .Select(sheet => sheet.OffcutId == null ? sheet : sheet with { Quantity = sheet.Quantity ?? 1 })
            .ToList();
        var smallest = parts.Where(part => !part.Shape.IsEmpty).Select(SolidArea).DefaultIfEmpty().Min();
        waiting = parts.Select((part, i) => new Waiting($"piece-{i}", part, smallest, TurningOf(part))).ToList();
    }

    public CutPlan Run()
    {
        token.ThrowIfCancellationRequested();
        GiveWholeSheets();
        LeaveOutWhatCannotFit();
        var offcuts = stock.Where(sheet => sheet.OffcutId != null).ToList();
        var full = stock.Where(sheet => sheet.OffcutId == null).ToList();
        if (!settings.OffcutsFirst || offcuts.Count == 0 || full.Count == 0)
        {
            Fill(stock, settings.TimeLimit);
        }
        else
        {
            Fill(offcuts, settings.TimeLimit / 2);
            var released = ReleaseThinOffcuts();
            Fill(full, TimeLeft());
            Fill(released, TimeLeft());
        }
        foreach (var item in waiting.Where(item => item.Count > 0))
            unplaced.Add(new UnplacedPart(item.Part, item.Count, WhyLeft(item)));
        return new CutPlan(materialId, sheets, unplaced);
    }

    /// <summary>One requested piece with the copies still to place.</summary>
    private sealed class Waiting(string name, CutPart part, double smallestPiece, PartTurning turning)
    {
        private Drawing? drawing;
        private IReadOnlyList<(double Width, double Height)>? turnedSizes;

        /// <summary>Names the drawing, because the engine takes drawings of one name for the same piece.</summary>
        public string Name { get; } = name;

        public CutPart Part { get; } = part;
        public int Count { get; set; } = part.Quantity;

        /// <summary>Taken off a finished layout because it measured wrong.</summary>
        public bool Rejected { get; set; }

        public PartTurning Turning { get; } = turning;

        /// <summary>Laid out with its true outline, because a wider one would no longer fit the sheet.</summary>
        public bool IsTight { get; set; }

        public Drawing Drawing => drawing ??=
            new Drawing(Name, ToProgram(IsTight ? Part.Shape : NestOutline.For(Part.Shape, smallestPiece)));

        /// <summary>The piece's bounds at every allowed angle, degree by degree.</summary>
        public IReadOnlyList<(double Width, double Height)> TurnedSizes => turnedSizes ??= MeasureTurned();

        private List<(double Width, double Height)> MeasureTurned()
        {
            var step = Turning switch
            {
                PartTurning.Any => 1,
                PartTurning.QuarterTurns => 90,
                _ => 180,
            };
            var outline = Region.From(new PathsD(Part.Shape.Paths.Select(path => NestOutline.Reduce(path, 0.05))));
            return Enumerable.Range(0, 180 / step)
                .Select(turn => outline.Rotate(turn * step * Math.PI / 180))
                .Select(turned => (turned.Width, turned.Height))
                .ToList();
        }
    }

    /// <summary>A sheet as the engine sees it, with where its frame starts on the real sheet.</summary>
    private sealed record Offered(SheetStock Source, NestPlateStock Plate, double X = 0, double Y = 0);

    private TimeSpan TimeLeft()
    {
        var left = settings.TimeLimit - clock.Elapsed;
        var least = settings.TimeLimit / 4;
        return left > least ? left : least;
    }

    /// <summary>
    /// A panel as large as the sheet has no margin to keep, because the sheet's edges are its own. Each one
    /// gets a new sheet to itself.
    /// </summary>
    private void GiveWholeSheets()
    {
        var full = stock.Where(sheet => sheet is { OffcutId: null, Outline: null, Quantity: null })
            .OrderBy(sheet => sheet.LengthMm * sheet.WidthMm).ToList();
        foreach (var item in waiting.Where(item => !item.Part.Shape.IsEmpty && !stock.Any(sheet => Fits(item, sheet))))
        {
            var placed = full.Select(sheet => (Sheet: sheet, Part: EdgeToEdge(item, sheet)))
                .FirstOrDefault(choice => choice.Part is not null);
            if (placed.Part is null)
                continue;
            for (; item.Count > 0; item.Count--)
                sheets.Add(new CutSheet(sheets.Count + 1, placed.Sheet, [placed.Part]));
        }
    }

    private PlacedPart? EdgeToEdge(Waiting item, SheetStock sheet)
    {
        foreach (var radians in item.Turning == PartTurning.None ? [0] : new[] { 0, Math.PI / 2 })
        {
            var shape = item.Part.Shape.Rotate(radians);
            var (spareX, spareY) = (sheet.LengthMm - shape.Width, sheet.WidthMm - shape.Height);
            if (Math.Min(spareX, spareY) < -LayoutCheck.Tolerance / 10)
                continue;
            return new PlacedPart(item.Part, Start(spareX) - shape.MinX, Start(spareY) - shape.MinY, radians);
        }
        return null;

        double Start(double spare) => Math.Clamp(spare / 2, 0, settings.EffectiveMarginMm);
    }

    private void LeaveOutWhatCannotFit()
    {
        foreach (var item in waiting.Where(item => item.Count > 0))
        {
            var reason = item.Part.Shape.IsEmpty ? "Chi tiết không có hình để cắt. Kiểm tra lại bản vẽ."
                : stock.Count == 0 ? "Chưa có tấm nào dùng được cho vật liệu này. Thêm khổ tấm rồi xếp lại."
                : stock.Any(sheet => Fits(item, sheet)) ? null
                : WhyTooLarge(item.Part);
            if (reason == null)
            {
                item.IsTight = !stock.Any(sheet => Fits(item, sheet, 2 * NestOutline.CoarseGrowth));
                continue;
            }
            unplaced.Add(new UnplacedPart(item.Part, item.Count, reason));
            item.Count = 0;
        }
    }

    private string WhyTooLarge(CutPart part)
    {
        if (TurningOf(part) == PartTurning.None
            && stock.Any(sheet => Fits(new Waiting("", part, 0, PartTurning.QuarterTurns), sheet)))
            return "Chi tiết chỉ vừa tấm khi xoay, mà vật liệu này đang đặt không xoay. Cho xoay hoặc chọn tấm khác.";
        var largest = stock.MaxBy(sheet => sheet.LengthMm * sheet.WidthMm)!;
        var margin = 2 * settings.EffectiveMarginMm;
        var usable = Size(largest.LengthMm - margin, largest.WidthMm - margin);
        return $"Chi tiết {Size(part.Shape.Width, part.Shape.Height)} mm lớn hơn chỗ dùng được của tấm lớn nhất "
            + $"({usable} mm sau khi chừa mép). Chọn tấm lớn hơn hoặc chia chi tiết ra.";

        static string Size(double x, double y) =>
            $"{Math.Max(x, y).ToString("0.#", Invariant)} × {Math.Min(x, y).ToString("0.#", Invariant)}";
    }

    private string WhyLeft(Waiting item)
    {
        if (item.Rejected)
            return "Xếp xong đo lại thấy khe không đủ nên đã bỏ chi tiết này ra. Tăng thời gian xếp rồi thử lại.";
        return stock.All(sheet => sheet.Quantity is { } count && Used(sheet) >= count)
            ? "Hết tấm. Thêm tấm rồi xếp lại."
            : "Chưa tìm được chỗ trên các tấm đang có. Thêm tấm hoặc tăng thời gian xếp rồi thử lại.";
    }

    private int Used(SheetStock sheet) => sheets.Count(used => used.Stock.Id == sheet.Id);

    private bool HasRoom(SheetStock sheet) =>
        Math.Min(sheet.LengthMm, sheet.WidthMm) > 2 * settings.EffectiveMarginMm + 1;

    private bool Fits(Waiting item, SheetStock sheet, double growth = 0)
    {
        var margin = 2 * (settings.EffectiveMarginMm - LayoutCheck.Tolerance);
        return item.TurnedSizes.Any(size =>
            size.Width + growth <= sheet.LengthMm - margin && size.Height + growth <= sheet.WidthMm - margin);
    }

    private PartTurning TurningOf(CutPart part)
    {
        if (!part.MayTurn)
            return PartTurning.None;
        var liesSquare = settings.Turning == PartTurning.Any && IsBox(part.Shape)
            && stock.Any(sheet => Fits(new Waiting("", part, 0, PartTurning.QuarterTurns), sheet));
        return liesSquare ? PartTurning.QuarterTurns : settings.Turning;
    }

    /// <summary>A strip or a panel. At an odd angle it only wastes sheet, and trying them all takes long.</summary>
    private static bool IsBox(Region shape) =>
        !shape.IsEmpty && shape.Paths.Max(Clipper.Area) > 0.995 * shape.Width * shape.Height;

    private static double SolidArea(CutPart part) => part.Shape.Paths.Select(Clipper.Area).Max();

    private void Fill(IReadOnlyList<SheetStock> choices, TimeSpan limit)
    {
        var items = waiting.Where(item => item.Count > 0 && choices.Any(sheet => Fits(item, sheet))).ToList();
        var offered = Offer(choices, items);
        if (items.Count == 0 || offered.Count == 0)
            return;
        var proposal = Search(items, offered.Select(offer => offer.Plate).ToList(), limit);
        if (proposal == null)
            return;
        var placing = items.ToDictionary(item => item.Name);
        foreach (var plate in proposal.Plates)
        {
            var source = offered.Single(offer => offer.Plate.Id == plate.Stock.Id);
            for (var copy = 0; copy < plate.Quantity; copy++)
                AddSheet(source, plate.Parts, placing);
        }
    }

    private void AddSheet(Offered source, IReadOnlyList<Part> parts, Dictionary<string, Waiting> placing)
    {
        var items = parts.Select(part => placing[part.BaseDrawing.Name]).ToList();
        var placed = parts.Select((part, i) => new PlacedPart(items[i].Part,
            part.Location.X * MmPerUnit + source.X, part.Location.Y * MmPerUnit + source.Y,
            CleanAngle(part.Rotation))).ToList();
        var offenders = LayoutCheck.Offenders(new CutSheet(0, source.Source, placed), settings.EffectiveGapMm,
            settings.EffectiveMarginMm);
        foreach (var index in offenders)
            items[index].Rejected = true;
        var kept = Enumerable.Range(0, placed.Count).Except(offenders).ToList();
        if (kept.Count == 0)
            return;
        foreach (var index in kept)
            items[index].Count--;
        sheets.Add(new CutSheet(sheets.Count + 1, source.Source, kept.Select(index => placed[index]).ToList()));
    }

    // Turning a program adds up rounding; a quarter turn must come out as one.
    private static double CleanAngle(double radians)
    {
        var quarters = Math.Round(radians / (Math.PI / 2));
        return Math.Abs(radians - quarters * Math.PI / 2) < 1e-7 ? quarters % 4 * Math.PI / 2 : radians;
    }

    /// <summary>Puts back offcuts that took hardly anything while other pieces still need a new sheet.</summary>
    private List<SheetStock> ReleaseThinOffcuts()
    {
        if (waiting.All(item => item.Count == 0))
            return [];
        var thin = sheets.Where(sheet => sheet.Usage < settings.MinimumOffcutUsage).ToList();
        foreach (var sheet in thin)
        {
            sheets.Remove(sheet);
            foreach (var placed in sheet.Parts)
                waiting.First(item => ReferenceEquals(item.Part, placed.Part)).Count++;
        }
        for (var i = 0; i < sheets.Count; i++)
            sheets[i] = sheets[i] with { Number = i + 1 };
        return thin.Select(sheet => sheet.Stock).DistinctBy(sheet => sheet.Id).ToList();
    }

    private NestPipelineResult? Search(List<Waiting> items, IReadOnlyList<NestPlateStock> offered, TimeSpan limit)
    {
        var search = NestingEngineRegistry.Create(SearchEngine);
        if (settings.StopWhenSettled)
            search = new SettlingEngine(search, settings.SettleTime);
        // When sheets run out the engine is asked twice, with pieces in holes and without, each time for the limit.
        if (offered.All(sheet => sheet.Quantity != null))
            limit /= 2;
        return Run(new DeadlineNestingEngine(search, limit), SearchEngine, items, offered)
            ?? Run(NestingEngineRegistry.Create(QuickEngine), QuickEngine, items, offered);
    }

    /// <summary>The engine's layout, or null when it found none in time or its layout breaks a rule.</summary>
    private NestPipelineResult? Run(INestingEngine engine, string name, List<Waiting> items,
        IReadOnlyList<NestPlateStock> offered)
    {
        var request = new NestPipelineRequest(name, items.Select(ToItem).ToList(), offered);
        try
        {
            var result = NestPipeline.Run(engine, name, request, new PlanNotes(this), token);
            return result is { CanKeep: true, IsValid: true, Plates.Count: > 0 } ? result : null;
        }
        catch (Exception failure) when (failure is TimeoutException or InvalidOperationException or ArgumentException
            or ArithmeticException or NotSupportedException)
        {
            return null;
        }
    }

    private NestItem ToItem(Waiting item)
    {
        // A step of zero lets the engine turn a piece freely; a full turn holds it still.
        var (step, end) = item.Turning switch
        {
            PartTurning.Any => (0.0, 0.0),
            PartTurning.QuarterTurns => (Math.PI / 2, 3 * Math.PI / 2),
            _ => (2 * Math.PI, 0.0),
        };
        return new NestItem { Drawing = item.Drawing, Quantity = item.Count, StepAngle = step, RotationEnd = end };
    }

    private List<Offered> Offer(IReadOnlyList<SheetStock> choices, List<Waiting> items)
    {
        var useful = choices.Where(sheet => items.Any(item => Fits(item, sheet)))
            .OrderByDescending(AreaOf)
            .ToList();
        var offcuts = 0;
        useful.RemoveAll(sheet => sheet.OffcutId != null && ++offcuts > MaxOffcutsOffered);
        var priced = useful.All(sheet => sheet.PriceVnd > 0);
        return useful.Select((sheet, i) => ToOffer(sheet, $"stock-{i}", priced ? sheet.PriceVnd : null))
            .OfType<Offered>()
            .ToList();
    }

    private static double AreaOf(SheetStock sheet) => sheet.Outline?.Area ?? sheet.LengthMm * sheet.WidthMm;

    private Offered? ToOffer(SheetStock sheet, string id, double? cost)
    {
        // A piece that just fits must not fail on rounding, and the finished layout is measured anyway.
        var margin = Math.Max(0, settings.EffectiveMarginMm - LayoutCheck.Tolerance) / MmPerUnit;
        var gap = settings.EffectiveGapMm / MmPerUnit;
        var spacing = new Spacing(margin, margin);
        if (sheet.Outline == null)
        {
            var size = new OpenNest.Geometry.Size(sheet.WidthMm / MmPerUnit, sheet.LengthMm / MmPerUnit);
            return new Offered(sheet,
                new NestPlateStock(id, size, sheet.Quantity, gap, spacing, 1, cost));
        }
        var material = NestOutline.Inside(sheet.Outline)
            .Intersect(Region.Rectangle(0, 0, sheet.LengthMm, sheet.WidthMm))
            .Pieces().MaxBy(piece => piece.Area);
        if (material == null || Math.Min(material.Width, material.Height) <= 2 * settings.EffectiveMarginMm + 1)
            return null;
        try
        {
            // The engine moves an outline to its own corner, so the corner's place is kept.
            var outline = new SheetOutline(ToPoints(material.Paths[0]), material.Paths.Skip(1).Select(ToPoints));
            return new Offered(sheet, new NestPlateStock(id, outline.Size, sheet.Quantity, gap, spacing, 1, cost,
                clampZones: null, outline), material.MinX, material.MinY);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static IEnumerable<Vector> ToPoints(PathD path) =>
        path.Select(point => new Vector(point.x / MmPerUnit, point.y / MmPerUnit));

    private static OpenNest.CNC.Program ToProgram(Region shape)
    {
        var program = new OpenNest.CNC.Program();
        foreach (var path in shape.Paths.OrderBy(Clipper.Area))
        {
            var points = ToPoints(path).ToList();
            program.Codes.Add(new RapidMove(points[0]));
            foreach (var point in points.Skip(1).Append(points[0]))
                program.Codes.Add(new LinearMove(point));
        }
        return program;
    }

    private sealed class PlanNotes(MaterialNest owner) : IProgress<NestJobProgress>
    {
        public void Report(NestJobProgress value)
        {
            if (value is not { Stage: NestJobStage.PlanImproved, Plan: { } plan } || owner.progress == null)
                return;
            var count = owner.sheets.Count + plan.Plates.Count;
            owner.progress.Report(new NestProgressNote(owner.materialId, count, owner.clock.Elapsed,
                $"Đang dùng {count} tấm, tìm cách xếp gọn hơn"));
        }
    }
}
