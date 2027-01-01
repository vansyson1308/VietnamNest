using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>
/// The laser page without its window: what was typed, what it costs and what comes next. Use it from one
/// thread; reading files and laying out sheets happen elsewhere and are handed in when done.
/// </summary>
public sealed class LaserDesk
{
    private const int MostUndo = 50;

    private readonly Stack<IReadOnlyList<LaserFile>> undo = new();
    private PriceBook prices;
    private LaserDeskView? view;

    // What the saved order holds; an equal reference means nothing was changed since.
    private LaserDraft? savedDraft;
    private JobLayout? savedLayout;
    private IReadOnlyList<LaserItem> laidOutItems = [];
    private bool wantsTodaysPrices;

    public LaserDesk(PriceBook prices)
    {
        ArgumentNullException.ThrowIfNull(prices);
        this.prices = prices;
        Materials = new MaterialChoices(prices);
    }

    /// <summary>Raised after every change, on the thread that made it.</summary>
    public event EventHandler? Changed;

    public MaterialChoices Materials { get; private set; }
    public LaserDraft Draft { get; private set; } = new();

    /// <summary>The sheets for the rows as they are now; null once a change made them wrong.</summary>
    public JobLayout? Layout { get; private set; }

    /// <summary>The leftovers that go on the shelf when the order is cut.</summary>
    public IReadOnlyList<OffcutProposal> KeptOffcuts { get; private set; } = [];

    /// <summary>The order as last saved, or null.</summary>
    public Order? Order { get; private set; }

    public bool CanUndo => undo.Count > 0 && !View.IsLocked;

    public LaserDeskView View => view ??= new LaserDeskBuilder(this, prices).Build();

    internal bool IsChanged => savedDraft is null
        ? !Draft.IsEmpty
        : Draft != savedDraft || Layout != savedLayout || wantsTodaysPrices;

    internal bool IsLocked => Order?.Status is OrderStatus.Cut or OrderStatus.Delivered or OrderStatus.Cancelled;

    /// <summary>The saved amounts stand until the order is changed, whatever the price book says by now.</summary>
    internal Quote? SavedQuote => Order is not null && savedDraft is not null && !wantsTodaysPrices
        && Layout == savedLayout && CostsTheSame(Draft, savedDraft) ? Order.Quote : null;

    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Adds files not in the table yet and returns how many were. Their pieces come with <see cref="Fill"/>.
    /// </summary>
    public int AddFiles(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var known = Draft.Files.Select(file => file.Path).OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = paths.Where(known.Add).Select(path => new LaserFile
        {
            Id = NewId(),
            Name = Path.GetFileName(path),
            Path = path,
            IsReading = true,
        }).ToList();
        if (added.Count > 0)
            ChangeFiles([.. Draft.Files, .. added]);
        return added.Count;
    }

    /// <summary>Puts files that were read in their places. Files taken out meanwhile are ignored.</summary>
    public void Fill(IReadOnlyList<ReadFile> reads)
    {
        ArgumentNullException.ThrowIfNull(reads);
        var byId = new Dictionary<string, ReadFile>();
        foreach (var read in reads)
            byId[read.FileId] = read;
        var files = Draft.Files.Select(file => byId.TryGetValue(file.Id, out var read)
            ? FilledFile.Of(file, read, Materials)
            : file);
        Apply(Draft with { Files = files.ToList() });
    }

    /// <summary>Changes how a file is read; it has to be read again, keeping the materials already chosen.</summary>
    public void ChangeReading(string fileId, Func<FileChoices, FileChoices> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        ChangeFiles(Draft.Files.Select(file => file.Id == fileId && file.Path is not null
            ? file with { Choices = change(file.Choices), IsReading = true }
            : file));
    }

    /// <summary>The shop says the size is right, so the file is not asked about again.</summary>
    public void KeepSize(string fileId) => ChangeFiles(Draft.Files.Select(file =>
        file.Id == fileId ? file with { SizeDoubt = "" } : file));

    /// <summary>A kind for many rows at once; each keeps its own thickness when that is sold.</summary>
    public void SetKind(IReadOnlyCollection<string> rowIds, string kind) =>
        ChangeRows(rowIds, row => WithMaterial(row, kind, row.ThicknessMm));

    public void SetThickness(IReadOnlyCollection<string> rowIds, double thicknessMm) =>
        ChangeRows(rowIds, row => WithMaterial(row, row.Kind, thicknessMm));

    public void SetMaterial(IReadOnlyCollection<string> rowIds, string materialId)
    {
        var kind = Materials.KindOf(materialId);
        if (Materials.Of(kind).FirstOrDefault(sheet => sheet.Id == materialId) is { } sheet)
            ChangeRows(rowIds, row => WithMaterial(row, kind, sheet.ThicknessMm));
    }

    public void SetQuantity(IReadOnlyCollection<string> rowIds, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        ChangeRows(rowIds, row => row with { Quantity = quantity, QuantityIsGuess = false });
    }

    /// <summary>Everything read from file names was looked at and is right.</summary>
    public void ConfirmGuesses() => ChangeFiles(Draft.Files.Select(file => file with
    {
        Rows = file.Rows.Select(row => row.HasGuess
            ? row with { MaterialIsGuess = row.MaterialIsGuess && row.MaterialId is null, QuantityIsGuess = false }
            : row).ToList(),
    }));

    /// <summary>Takes rows out; a file whose rows are all gone goes with them.</summary>
    public void Remove(IReadOnlyCollection<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var gone = ids.ToHashSet();
        var files = Draft.Files.Where(file => !gone.Contains(file.Id))
            .Select(file => file.Rows.Any(row => gone.Contains(row.Id))
                ? file with { Rows = file.Rows.Where(row => !gone.Contains(row.Id)).ToList() }
                : file)
            .Where(file => file.Rows.Count > 0 || file.IsReading || file.Fault.Length > 0);
        ChangeFiles(files);
    }

    /// <summary>
    /// Fills in quantities from names and numbers copied out of Excel. A name that fits a file with
    /// several pieces sets how many of the whole drawing are wanted.
    /// </summary>
    public PasteResult PasteQuantities(string text)
    {
        var paste = new QuantityPaste(Draft.Files, QuantityList.Parse(text));
        if (paste.Result.Filled > 0)
            ChangeFiles(paste.Files);
        return paste.Result;
    }

    /// <summary>Changes the customer, the charges and the notes: everything but the files.</summary>
    public void Edit(Func<LaserDraft, LaserDraft> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (!IsLocked)
            Apply(change(Draft) with { Files = Draft.Files });
    }

    /// <summary>Gives up on files still being read: new ones leave, others stay as they were.</summary>
    public void StopReading() => Apply(Draft with
    {
        Files = Draft.Files.Where(file => !file.IsReading || file.Rows.Count > 0)
            .Select(file => file.IsReading ? LastRead(file) : file).ToList(),
    });

    /// <summary>Takes back the last change to the files and rows.</summary>
    public void Undo()
    {
        if (!CanUndo)
            return;
        // A file read since then need not be read a second time.
        var current = Draft.Files.ToDictionary(file => file.Id);
        Apply(Draft with
        {
            Files = undo.Pop().Select(file => file.IsReading && current.TryGetValue(file.Id, out var read)
                ? read
                : file).ToList(),
        });
    }

    /// <summary>Takes sheets laid out for <paramref name="items"/>; ignored when the rows changed meanwhile.</summary>
    public bool UseLayout(JobLayout layout, IReadOnlyList<LaserItem> items)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!IsSameCut(items, Draft.ToJob().Items))
            return false;
        Layout = layout;
        laidOutItems = items;
        KeptOffcuts = Draft.SheetCharge == SheetCharge.CustomerSupplied ? [] : layout.Offcuts;
        Refresh();
        return true;
    }

    public void KeepOffcuts(IReadOnlyList<OffcutProposal> kept)
    {
        KeptOffcuts = kept;
        Refresh();
    }

    /// <summary>The order to save: the prices on screen, and the sheets when they are laid out.</summary>
    public Order ToOrder()
    {
        var order = Order ?? new Order { Id = "", Number = "" };
        var layoutChanged = Layout != savedLayout;
        return order with
        {
            Customer = Draft.Customer,
            DueOn = Draft.DueOn,
            Notes = Draft.Notes,
            Laser = Draft.ToJob(),
            Quote = View.Quote,
            UsesSamplePrices = SavedQuote is null ? prices.IsSample : order.UsesSamplePrices,
            CutPlans = Layout?.Plans ?? [],

            // Files sent to the machine no longer match, so they have to be made again.
            Status = order.Status == OrderStatus.InProduction && layoutChanged ? OrderStatus.Accepted : order.Status,
        };
    }

    /// <summary>Keeps the order as the store returned it: the next save needs exactly that one.</summary>
    public void Saved(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Order = order;
        Draft = Draft with { OrderNumber = order.Number };
        savedDraft = Draft;
        savedLayout = Layout;
        wantsTodaysPrices = false;
        Refresh();
    }

    /// <summary>Drops the amounts an opened order was saved with for what the price book says now.</summary>
    public void UseTodaysPrices()
    {
        if (IsLocked)
            return;
        wantsTodaysPrices = true;
        Refresh();
    }

    /// <param name="sheets">The order's sheets from <see cref="ShopSession.LayoutOf"/>, or null for none.</param>
    public void Open(Order order, JobLayout? sheets)
    {
        ArgumentNullException.ThrowIfNull(order);
        Start(LaserDraft.Of(order, Materials));
        Order = order;
        if (sheets is { Plans.Count: > 0 })
        {
            Layout = sheets;
            laidOutItems = Draft.ToJob().Items;
            KeptOffcuts = Draft.SheetCharge == SheetCharge.CustomerSupplied ? [] : Layout.Offcuts;
        }
        savedDraft = Draft;
        savedLayout = Layout;
        Refresh();
    }

    /// <summary>Goes on with a draft kept from last time, for an order saved before or for a new one.</summary>
    public void Resume(LaserDraft draft, Order? order)
    {
        ArgumentNullException.ThrowIfNull(draft);
        Start(draft);
        Order = order;
        if (order is not null)
            savedDraft = new LaserDraft { OrderNumber = order.Number };
        Refresh();
    }

    public void StartNew()
    {
        Start(new LaserDraft());
        Refresh();
    }

    /// <summary>The same drawings as a new quote, at today's prices and on new sheets.</summary>
    public void CopyAsNew()
    {
        Start(Draft with { OrderNumber = null, DueOn = null });
        Refresh();
    }

    /// <summary>Takes a changed price book. Materials already chosen stay chosen.</summary>
    public void UsePrices(PriceBook changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        if (ReferenceEquals(changed, prices))
            return;
        prices = changed;
        Materials = new MaterialChoices(changed);
        Refresh();
    }

    /// <summary>The file as it was before its reading was changed.</summary>
    private LaserFile LastRead(LaserFile file) =>
        undo.SelectMany(files => files).FirstOrDefault(known => known.Id == file.Id && !known.IsReading)
        ?? file with { IsReading = false };

    private LaserRow WithMaterial(LaserRow row, string? kind, double? thicknessMm) => row with
    {
        Kind = kind,
        ThicknessMm = thicknessMm,
        MaterialId = Materials.Find(kind, thicknessMm)?.Id,
        MaterialIsGuess = false,
    };

    private void ChangeRows(IReadOnlyCollection<string> ids, Func<LaserRow, LaserRow> change)
    {
        var wanted = ids.ToHashSet();
        ChangeFiles(Draft.Files.Select(file => file.Rows.Any(row => wanted.Contains(row.Id))
            ? file with { Rows = file.Rows.Select(row => wanted.Contains(row.Id) ? change(row) : row).ToList() }
            : file));
    }

    private void ChangeFiles(IEnumerable<LaserFile> files)
    {
        if (IsLocked)
            return;
        var changed = files.ToList();
        if (changed.SequenceEqual(Draft.Files))
            return;
        undo.Push(Draft.Files);
        if (undo.Count > MostUndo)
            ForgetOldest();
        Apply(Draft with { Files = changed });
    }

    private void ForgetOldest()
    {
        var kept = undo.Take(MostUndo).Reverse().ToList();
        undo.Clear();
        kept.ForEach(undo.Push);
    }

    private void Apply(LaserDraft draft)
    {
        var chargeChanged = draft.SheetCharge != Draft.SheetCharge;
        Draft = draft;
        if (Layout is not null && (!IsSameCut(laidOutItems, draft.ToJob().Items)
            || chargeChanged && !AllowsOffcuts(draft.SheetCharge, Layout)))
        {
            Layout = null;
            KeptOffcuts = [];
        }
        else if (chargeChanged && Layout is not null)
            KeptOffcuts = draft.SheetCharge == SheetCharge.CustomerSupplied ? [] : Layout.Offcuts;
        Refresh();
    }

    private void Start(LaserDraft draft)
    {
        undo.Clear();
        Draft = draft;
        Order = null;
        Layout = null;
        KeptOffcuts = [];
        laidOutItems = [];
        savedDraft = null;
        savedLayout = null;
        wantsTodaysPrices = false;
    }

    private void Refresh()
    {
        view = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A new phone number or due date leaves the amounts of an old order as they were agreed.</summary>
    private static bool CostsTheSame(LaserDraft first, LaserDraft second) =>
        first.Files == second.Files && first.SheetCharge == second.SheetCharge && first.Rush == second.Rush
        && first.DiscountPercent == second.DiscountPercent && first.Extras == second.Extras;

    /// <summary>A customer's own sheet and the shop's leftovers never mix.</summary>
    private static bool AllowsOffcuts(SheetCharge charge, JobLayout layout) =>
        charge != SheetCharge.CustomerSupplied
        || layout.Plans.SelectMany(plan => plan.Sheets).All(sheet => sheet.Stock.OffcutId is null);

    private static bool IsSameCut(IReadOnlyList<LaserItem> first, IReadOnlyList<LaserItem> second) =>
        first.Count == second.Count && first.Zip(second).All(pair =>
            ReferenceEquals(pair.First.Shape, pair.Second.Shape) && pair.First.MaterialId == pair.Second.MaterialId
            && pair.First.Quantity == pair.Second.Quantity && ReferenceEquals(pair.First.Marks, pair.Second.Marks));
}
