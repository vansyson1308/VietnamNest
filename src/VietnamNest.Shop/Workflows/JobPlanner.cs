using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Lays all parts of an order on sheets. Signs share sheets with each other. Customer drawings get sheets of
/// their own, because the customer pays for, or even brings, the sheets opened for them.
/// </summary>
internal sealed class JobPlanner(PriceBook prices, OffcutStore offcuts, MachineMemory machines,
    LayoutOptions options, IProgress<NestProgressNote>? progress, CancellationToken cancel)
{
    // Most signs fill part of one sheet; a longer search then only tidies the leftover.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);

    private readonly HashSet<string> takenOffcuts = [];

    public IReadOnlyList<CutPlan> Plan(IReadOnlyList<SignBuild> signs, LaserJob? laser)
    {
        var plans = Nest(signs.SelectMany((build, sign) => PartsOf(build, sign)).ToList(), options.UseOffcuts);
        if (laser is null)
            return plans;
        var brought = laser.SheetCharge == SheetCharge.CustomerSupplied;
        return Merge(plans, Nest(DrawingsOf(laser), options.UseOffcuts && !brought));

        IEnumerable<CutPart> PartsOf(SignBuild build, int sign) => build.Parts.Select(part => part with
        {
            Name = signs.Count == 1 ? part.Name : $"Biển {SignCodes.PrefixOf(sign, signs.Count)}: {part.Name}",
            Quantity = part.Quantity * Math.Max(1, build.Spec.Quantity),
        });
    }

    private List<CutPart> DrawingsOf(LaserJob job) => job.Items.Select((item, i) => new CutPart
    {
        Id = $"{SignCodes.Laser}{i + 1}",
        Name = item.Name,
        Shape = item.Shape,
        Marks = item.Marks,
        Quantity = Math.Max(0, item.Quantity),
        MaterialId = item.MaterialId,
        MayTurn = prices.Material(item.MaterialId)?.PartsMayTurn ?? true,
    }).ToList();

    private List<CutPlan> Nest(List<CutPart> parts, bool useOffcuts)
    {
        var plans = new List<CutPlan>();
        foreach (var group in parts.GroupBy(part => (part.MaterialId, part.Color)))
        {
            var (id, color) = group.Key;
            var material = prices.Material(id);
            var stock = material is null ? [] : StockOf(material, color, useOffcuts);
            var note = progress is null ? null
                : new NamedProgress(progress, SheetColors.NameOf(material?.Name ?? id, color));
            plans.AddRange(SheetNester.Plan(group.ToList(), stock, SettingsFor(material), note, cancel)
                .Select(plan => plan with { Color = color }));
        }
        takenOffcuts.UnionWith(plans.SelectMany(plan => plan.Sheets)
            .Select(sheet => sheet.Stock.OffcutId).OfType<string>());
        return plans;
    }

    private List<SheetStock> StockOf(SheetMaterial material, string color, bool useOffcuts)
    {
        var sizes = options.SheetSizes is { } chosen && chosen.TryGetValue(material.Id, out var size)
            ? [material.Sizes.FirstOrDefault(known => Matches(known, size)) ?? new SheetSize(size.W, size.L, 0)]
            : material.Sizes;
        var stock = sizes.Select(known => FullSheet(material, color, known)).ToList();
        if (useOffcuts)
        {
            stock.AddRange(offcuts.Available(material.Id, options.OrderNumber)
                .Where(offcut => offcut.Color == color && !takenOffcuts.Contains(offcut.Id))
                .Select(offcut => OffcutStore.ToStock(offcut, prices)));
        }
        return stock;
    }

    private static bool Matches(SheetSize known, (double W, double L) size) =>
        Math.Abs(Math.Min(known.WidthMm, known.LengthMm) - Math.Min(size.W, size.L)) < 0.5
        && Math.Abs(Math.Max(known.WidthMm, known.LengthMm) - Math.Max(size.W, size.L)) < 0.5;

    private static SheetStock FullSheet(SheetMaterial material, string color, SheetSize size)
    {
        var (width, length) = (Math.Min(size.WidthMm, size.LengthMm), Math.Max(size.WidthMm, size.LengthMm));
        var price = material.PriceOf(size);
        return new SheetStock
        {
            Id = $"{material.Id}-{PriceText.Number(width)}x{PriceText.Number(length)}",
            Name = $"{SheetColors.NameOf(material, color)}, {PriceText.Number(width)} x {PriceText.Number(length)} mm",
            MaterialId = material.Id,
            Color = color,
            LengthMm = length,
            WidthMm = width,
            // A size typed in for one job costs its share of the sheet the shop has a price for.
            PriceVnd = price > 0 ? price : SheetPricing.ValueOf(material, width * length),
        };
    }

    private NestSettings SettingsFor(SheetMaterial? material)
    {
        var usual = material is null ? new NestSettings()
            : machines.RouterBitFor(material) is { } bit ? NestSettings.ForRouter(bit)
            : NestSettings.ForLaser(material.ThicknessMm);
        return usual with
        {
            PartGapMm = options.PartGapMm ?? usual.PartGapMm,
            EdgeMarginMm = options.EdgeMarginMm ?? usual.EdgeMarginMm,
            TimeLimit = options.TimePerMaterial,
            SettleTime = Patience,
        };
    }

    /// <summary>One plan for each material and color, its sheets numbered from 1.</summary>
    private static List<CutPlan> Merge(List<CutPlan> signs, List<CutPlan> laser) =>
        signs.Concat(laser).GroupBy(plan => (plan.MaterialId, plan.Color)).Select(group => new CutPlan(
            group.Key.MaterialId,
            group.SelectMany(plan => plan.Sheets).Select((sheet, i) => sheet with { Number = i + 1 }).ToList(),
            group.SelectMany(plan => plan.Unplaced).ToList())
        { Color = group.Key.Color }).ToList();

    /// <summary>Says which material is being worked on.</summary>
    private sealed class NamedProgress(IProgress<NestProgressNote> outer, string material) : IProgress<NestProgressNote>
    {
        public void Report(NestProgressNote note) =>
            outer.Report(note with { Text = $"{material}: {LowerFirst(note.Text)}" });

        private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];
    }
}
