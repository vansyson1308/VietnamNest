using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Everything the windows ask for, from a typed sign to cut files. One serves the whole app; every member
/// may be called from a background thread. Failures of the shop's own files come as
/// <see cref="ShopDataException"/>, whose message is ready to show.
/// </summary>
public sealed class ShopSession
{
    private static readonly SignEstimate Unpriced = new(new SignCost(), [], []);

    private readonly SignDrafter drafter;
    private readonly MachineMemory machines;
    private volatile PriceState prices;

    public ShopSession(ShopFolder folder, InstalledFonts fonts)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(fonts);
        (Folder, Fonts) = (folder, fonts);
        Orders = new OrderStore(folder);
        Photos = new PhotoStore(folder);
        Offcuts = new OffcutStore(folder);
        PriceBooks = new PriceBookStore(folder);
        Profiles = new ShopProfileStore(folder);
        Backups = new BackupService(folder);
        drafter = new SignDrafter(fonts);
        machines = new MachineMemory(folder);
        prices = Read(out var problem);
        PriceProblem = problem;
    }

    public ShopFolder Folder { get; }
    public InstalledFonts Fonts { get; }
    public OrderStore Orders { get; }
    public PhotoStore Photos { get; }
    public OffcutStore Offcuts { get; }
    public PriceBookStore PriceBooks { get; }
    public ShopProfileStore Profiles { get; }
    public BackupService Backups { get; }

    /// <summary>The prices in use. Changes with <see cref="SavePrices"/> and <see cref="ReloadPrices"/>.</summary>
    public PriceBook Prices => prices.Book;

    /// <summary>What was wrong with the price file when it was last read; null when nothing was.</summary>
    public DataProblem? PriceProblem { get; private set; }

    /// <param name="isSample">True while the shop has not said that these prices are its own.</param>
    public void SavePrices(PriceBook book, bool isSample = false)
    {
        prices = new PriceState(PriceBooks.Save(book, isSample));
        PriceProblem = null;
    }

    /// <summary>Reads the price file again, after a backup was restored.</summary>
    public void ReloadPrices()
    {
        prices = Read(out var problem);
        PriceProblem = problem;
    }

    /// <summary>One sign with parts, LEDs and prices, before any sheet is laid out.</summary>
    public SignDraft DraftSign(SignSpec spec, Customer customer, CancellationToken cancel = default)
    {
        var current = prices;
        var sign = drafter.Draft(spec, current, "", cancel);
        return ToDraft(sign, IsEmpty(sign)
            ? Unpriced
            : SignPricer.Estimate(sign.Build, [], current.Book, customer.Kind));
    }

    /// <summary>Lays every sign and drawing of an order on sheets and prices each sign on its share of them.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<JobLayout> LayOutAsync(IReadOnlyList<SignSpec> signs, LaserJob? laser, Customer customer,
        LayoutOptions options, IProgress<NestProgressNote>? progress, CancellationToken cancel) => Task.Run(() =>
    {
        var current = prices;
        var drafted = Draft(signs, current, cancel);
        var planner = new JobPlanner(current.Book, Offcuts, machines, options, progress, cancel);
        var plans = planner.Plan(drafted.Select(sign => sign.Build).ToList(), laser);
        return Assemble(drafted, laser, plans, customer, current.Book);
    }, cancel);

    /// <summary>A saved order with its sheets as they were laid out, priced with today's prices.</summary>
    public JobLayout LayoutOf(Order order, CancellationToken cancel = default)
    {
        var current = prices;
        var drafted = Draft(order.Signs, current, cancel);
        return Assemble(drafted, order.Laser, order.CutPlans, order.Customer, current.Book);
    }

    /// <summary>
    /// The quote for the prices chosen, in the order of <see cref="JobLayout.Signs"/>. A sign without one
    /// takes <see cref="SuggestPrice"/>. Works before sheets are laid out too, on a layout that holds only
    /// drafts.
    /// </summary>
    public Quote QuoteFor(JobLayout layout, IReadOnlyList<SellingPrice?> chosen, IReadOnlyList<QuoteLine> extras)
    {
        var offers = layout.Signs
            .Select((sign, i) => (Sign: sign, Price: chosen.ElementAtOrDefault(i) ?? SuggestPrice(sign)))
            .Where(offer => offer.Price is not null)
            .Select(offer => new SignOffer(offer.Sign.Build, OnCostOf(offer.Sign, offer.Price!))).ToList();
        if (layout.Laser is not { } laser)
            return QuoteBuilder.ForSigns(offers, extras, Prices);
        return offers.Count == 0
            ? QuoteBuilder.ForLaser(laser, extras, Prices)
            : QuoteBuilder.ForSigns(offers, [.. laser.Lines, .. extras], Prices);
    }

    /// <summary>
    /// The middle one of the shop's own prices that reach the margin it wants: each way of pricing goes wrong
    /// on some sign, and the middle is rarely the one that did. Without any, the price worked out from cost.
    /// Null when nothing could be priced.
    /// </summary>
    public static SellingPrice? SuggestPrice(SignDraft sign)
    {
        var good = sign.Estimate.Prices
            .Where(price => price.Method != PriceMethod.CostPlusMargin && price.Verdict == PriceVerdict.Good)
            .OrderBy(price => price.UnitVnd).ToList();
        return good.Count > 0 ? good[(good.Count - 1) / 2] : sign.Estimate.Prices.LastOrDefault();
    }

    /// <summary>
    /// A machine for each material and color on the sheets: the one it, or another thickness of it, was last sent to,
    /// else the usual one. Give the order's number to get file names no other order has.
    /// </summary>
    public IReadOnlyList<MachineChoice> DefaultMachines(JobLayout layout, string? orderNumber = null)
    {
        var plans = layout.Plans.Where(plan => plan.Sheets.Count > 0).ToList();
        var codes = FileCodes.MakeUnique(plans.Select(plan => FileCodes.For(MaterialOf(plan), orderNumber)));
        return plans.Zip(codes, (plan, code) =>
        {
            var choice = machines.ChoiceFor(MaterialOf(plan));
            return choice with { Color = plan.Color, Settings = choice.Settings with { FileCode = code } };
        }).ToList();
    }

    /// <summary>The id of the file format a kind of material goes to unless another is chosen.</summary>
    public string UsualFormatOf(MaterialFamily family) => machines.FormatFor(family);

    /// <summary>Sends every sheet of this kind to one format from now on.</summary>
    public void SetUsualFormat(MaterialFamily family, string formatId) => machines.SetFormat(family, formatId);

    /// <summary>Bit, speed and depth to begin a test cut with. The worker must say where Z0 is.</summary>
    public RouterSettings StartingRouter(string materialId, RouterZero zero) =>
        RouterStarts.For(Prices.Material(materialId) ?? Unknown(materialId), zero);

    /// <summary>
    /// Writes every sheet for the machine chosen for its material. All files are written or none; names
    /// already in the folder come back in <see cref="ExportResult.ExistingFiles"/> unless overwriting.
    /// </summary>
    public ExportResult ExportCutting(JobLayout layout, IReadOnlyList<MachineChoice> chosen, string folder,
        bool overwrite)
    {
        var plans = layout.Plans.Where(plan => plan.Sheets.Count > 0).ToList();
        var choices = plans.Select(plan => chosen.FirstOrDefault(choice =>
                choice.MaterialId == plan.MaterialId && choice.Color == plan.Color)
            ?? chosen.FirstOrDefault(choice => choice.MaterialId == plan.MaterialId)
            ?? machines.ChoiceFor(MaterialOf(plan))).ToList();
        var codes = FileCodes.MakeUnique(choices.Zip(plans, (choice, plan) => choice.Settings.FileCode.Length > 0
            ? choice.Settings.FileCode
            : FileCodes.For(MaterialOf(plan), null)));
        var jobs = new List<SheetExport>();
        for (var i = 0; i < plans.Count; i++)
        {
            if (MachineFormat.Find(choices[i].FormatId) is not { } format)
                return Refused($"Chưa chọn loại file cho {MaterialOf(plans[i]).Name}. Chọn máy rồi xuất lại.");
            jobs.Add(new SheetExport(plans[i].Sheets, format, choices[i].Settings with { FileCode = codes[i] }));
        }
        var result = CutExporter.ExportAll(jobs, folder, overwrite);
        if (result.Succeeded)
            machines.Remember(plans.Zip(choices, (plan, choice) => (MaterialOf(plan), choice)));
        return result;
    }

    /// <summary>
    /// Saves an order, under a new number when it has none, and keeps the leftovers on its sheets aside for it, so
    /// that no other order plans on them.
    /// </summary>
    /// <exception cref="ShopDataException">
    /// The order was changed in another window, or another order took one of the leftovers; nothing is saved then.
    /// </exception>
    public Order SaveOrder(Order order)
    {
        // What a cut order used has left the shelf for good.
        if (order.Status is OrderStatus.Cut or OrderStatus.Delivered or OrderStatus.Cancelled)
            return order.Number.Length == 0 ? Orders.Create(order) : Orders.Save(order);
        var wanted = OffcutsOf(order);
        Offcuts.RequireAvailable(wanted, order.Number.Length > 0 ? order.Number : null);
        var saved = order.Number.Length == 0 ? Orders.Create(order) : Orders.Save(order);
        Offcuts.HoldOnly(wanted, saved.Number);
        return saved;
    }

    /// <summary>Call before cutting files are made: a leftover may have been let go or used since.</summary>
    /// <exception cref="ShopDataException">A leftover on the order's sheets is not there for it any more.</exception>
    public void CheckOffcuts(Order order) => Offcuts.RequireAvailable(OffcutsOf(order), order.Number);

    /// <summary>
    /// Takes up an order that was cancelled or removed. Its leftovers are held again; when another order has
    /// taken one meanwhile, the sheets are dropped and have to be laid out anew.
    /// </summary>
    public Order TakeUpAgain(Order order)
    {
        try
        {
            return SaveOrder(order);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Conflict && OffcutsOf(order).Count > 0
            && !Offcuts.AreAvailable(OffcutsOf(order), order.Number))
        {
            return SaveOrder(order with { CutPlans = [] });
        }
    }

    private static List<string> OffcutsOf(Order order) => order.CutPlans.SelectMany(plan => plan.Sheets)
        .Select(sheet => sheet.Stock.OffcutId).OfType<string>().Distinct().ToList();

    /// <summary>
    /// Records that the sheets were cut: leftovers used leave the shelf, those kept go on it, and the order
    /// becomes <see cref="OrderStatus.Cut"/>. Returns the order as saved.
    /// </summary>
    public Order MarkCut(Order order, JobLayout layout, IReadOnlyList<OffcutProposal> kept)
    {
        var saved = Orders.Save(order with { Status = OrderStatus.Cut, CutPlans = layout.Plans });
        return KeepOrTakeBack(order, saved, () => Offcuts.MarkCut(order.Number, layout.Plans, kept));
    }

    /// <summary>Takes <see cref="MarkCut"/> back; the order is in production again.</summary>
    public Order UndoCut(Order order)
    {
        var saved = Orders.Save(order with { Status = OrderStatus.InProduction });
        return KeepOrTakeBack(order, saved, () => Offcuts.UndoCut(order.Number));
    }

    // The shelf may refuse, and then the order must not say it was done.
    private Order KeepOrTakeBack(Order before, Order saved, Action changeShelf)
    {
        try
        {
            changeShelf();
            return saved;
        }
        catch
        {
            Orders.TakeBack(saved, before);
            throw;
        }
    }

    private static bool IsEmpty(DraftedSign sign) => sign.Build.Artwork.Glyphs.Count == 0;

    /// <summary>Keeps what the shop chose, or typed over it, and takes the cost of the sheets as laid out.</summary>
    private static SellingPrice OnCostOf(SignDraft sign, SellingPrice price) => price with
    {
        Copies = Math.Max(1, sign.Spec.Quantity),
        CostVnd = sign.Estimate.Cost.TotalVnd,
        CostIsComplete = sign.Estimate.Cost.IsComplete,
    };

    private static SignDraft ToDraft(DraftedSign sign, SignEstimate estimate) =>
        new(sign.Build.Spec, sign.Build, estimate)
        {
            // A font that failed leaves nothing to build, which needs no second message.
            Notices = NoticeDigest.Of(IsEmpty(sign) && sign.ArtworkNotices.Count > 0
                ? sign.ArtworkNotices
                : [.. sign.ArtworkNotices, .. sign.Build.Notices, .. estimate.Notices]),
        };

    private List<DraftedSign> Draft(IReadOnlyList<SignSpec> signs, PriceState current, CancellationToken cancel) =>
        signs.Select((spec, i) => drafter.Draft(spec, current, SignCodes.PrefixOf(i, signs.Count), cancel)).ToList();

    private static JobLayout Assemble(List<DraftedSign> signs, LaserJob? laser, IReadOnlyList<CutPlan> plans,
        Customer customer, PriceBook book)
    {
        var (signPlans, laserPlans) = (Only(plans, isLaser: false), Only(plans, isLaser: true));
        var shopSheets = laser?.SheetCharge == SheetCharge.CustomerSupplied ? signPlans : plans;
        var leftovers = shopSheets.SelectMany(plan => OffcutPlanner.Propose(plan, book)).ToList();
        var signLeftovers = signPlans.SelectMany(plan => OffcutPlanner.Propose(plan, book)).ToList();
        var shares = new SheetShares(book, signs.Count).Split(signPlans, signLeftovers);
        var drafts = signs.Select((sign, i) => ToDraft(sign, IsEmpty(sign)
            ? Unpriced
            : SignPricer.Estimate(sign.Build, signPlans, book, customer.Kind, shares[i]))).ToList();
        var priced = laser is null ? null : LaserPricer.Estimate(laser, laserPlans, book,
            CutFrom(laserPlans, leftovers));
        return new JobLayout
        {
            Plans = plans,
            Signs = drafts,
            Laser = priced,
            Offcuts = leftovers,
            Notices = NoticeDigest.Of([.. Unplaced(plans), .. EdgeToEdge(plans), .. priced?.Notices ?? []]),
        };
    }

    private static List<OffcutProposal> CutFrom(IReadOnlyList<CutPlan> plans, List<OffcutProposal> leftovers) =>
        leftovers.Where(piece => plans.Any(plan => plan.MaterialId == piece.MaterialId
            && plan.Sheets.Any(sheet => sheet.Number == piece.SheetNumber))).ToList();

    private static List<CutPlan> Only(IReadOnlyList<CutPlan> plans, bool isLaser) => plans.Select(plan => plan with
    {
        Sheets = plan.Sheets
            .Where(sheet => sheet.Parts.Any(part => SignCodes.IsLaser(part.Part.Id)) == isLaser).ToList(),
        Unplaced = plan.Unplaced.Where(left => SignCodes.IsLaser(left.Part.Id) == isLaser).ToList(),
    }).Where(plan => plan.Sheets.Count + plan.Unplaced.Count > 0).ToList();

    private static IEnumerable<Notice> Unplaced(IReadOnlyList<CutPlan> plans) => plans
        .SelectMany(plan => plan.Unplaced).GroupBy(left => left.Reason).Select(group =>
        {
            var names = group.Select(left => left.Part.Name).Distinct().ToList();
            var more = names.Count > 2 ? $" và {names.Count - 2} chi tiết khác" : "";
            return new Notice(NoticeLevel.Problem,
                $"{string.Join("; ", names.Take(2))}{more} chưa xếp được. {group.Key}");
        });

    /// <summary>Pieces as large as their sheet: sheets differ by a few millimeters, so measure first.</summary>
    private static IEnumerable<Notice> EdgeToEdge(IReadOnlyList<CutPlan> plans)
    {
        const double noMargin = 1;
        var names = plans.SelectMany(plan => plan.Sheets).Where(sheet => sheet.Parts is [var only]
                && Math.Min(sheet.Stock.LengthMm - only.OnSheet().Width, sheet.Stock.WidthMm - only.OnSheet().Height)
                    < noMargin)
            .Select(sheet => sheet.Parts[0].Part.Name).Distinct().ToList();
        if (names.Count > 0)
        {
            yield return new Notice(NoticeLevel.Info, $"{string.Join("; ", names)} lấy hết khổ tấm, không còn mép "
                + "để chừa. Đo tấm thật trước khi cắt.");
        }
    }

    private SheetMaterial MaterialOf(CutPlan plan) => Prices.Material(plan.MaterialId) ?? Unknown(plan.MaterialId);

    private static SheetMaterial Unknown(string id) =>
        new() { Id = id, Name = id, Family = MaterialFamily.Other, ThicknessMm = 3 };

    private static ExportResult Refused(string text) => new([], [new Notice(NoticeLevel.Problem, text)]);

    private PriceState Read(out DataProblem? problem)
    {
        var loaded = PriceBooks.Load();
        problem = loaded.Problem;
        return new PriceState(loaded.Value);
    }
}
