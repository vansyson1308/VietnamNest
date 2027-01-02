#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Lays sheets out, telling how far it is.</summary>
public delegate Task<JobLayout> LayoutWork(IProgress<NestProgressNote>? progress, CancellationToken cancel);

/// <summary>
/// The sign page without its window: what was typed, what it comes to, and which step is next. Results are
/// worked out in the background a moment after the last edit; until then the old ones stay, marked as old.
/// </summary>
public sealed class SignDesk(ShopSession session, TimeSpan? typingPause = null, TimeProvider? clock = null)
{
    public static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);

    private readonly TimeSpan pause = typingPause ?? TypingPause;
    private readonly Dictionary<Guid, DraftedItem> drafts = [];
    private InputHistory<SignInput> history = new(new SignInput(), clock);
    private CancellationTokenSource? working;
    private LaidOutJob? laidOut;
    private SavedJob? saved;
    private bool isPrinted;
    private bool isExported;

    private sealed record DraftedItem(SignSpec Spec, CustomerKind Kind, PriceBook Prices, SignDraft Draft);

    /// <param name="Prices">The price book the costs are from.</param>
    private sealed record LaidOutJob(JobLayout Layout, IReadOnlyList<SignSpec> Specs, CustomerKind Kind,
        PriceBook Prices);

    private sealed record SavedJob(Order Order, SignInput Input);

    /// <summary>Something on the page is out of date. Raised on the thread that made the edit.</summary>
    public event Action? Changed;

    public SignInput Input => history.Current;
    public bool CanUndo => history.CanUndo;
    public bool CanRedo => history.CanRedo;

    /// <summary>The order on screen once it is saved or opened.</summary>
    public Order? Order => saved?.Order;

    /// <summary>True while the results shown are for an earlier input.</summary>
    public bool IsWorking { get; private set; }

    /// <summary>Why the last calculation stopped, or null.</summary>
    public string? Failure { get; private set; }

    /// <summary>Ends when the results are for what is typed now.</summary>
    public Task Settled { get; private set; } = Task.CompletedTask;

    public bool IsLayingOut { get; private set; }

    /// <summary>True when closing would lose something.</summary>
    public bool HasUnsavedWork => HasContent && !IsAsSaved;

    public bool HasContent => Input.Items.Any(item => HasArtwork(item.Spec)) || Input.Customer.Name.Length > 0;

    public SignDraft? Draft => DraftOf(Input.Item);

    /// <summary>The sheets for exactly the signs typed now, or null when they have to be laid out (again).</summary>
    public JobLayout? Layout => laidOut is { } job && (IsAsSaved || ReferenceEquals(job.Prices, session.Prices))
        && job.Specs.SequenceEqual(Input.Specs) ? job.Layout with { Signs = PricedFor(job) } : null;

    /// <summary>The offers for the sign on screen, in the order of the price list.</summary>
    public IReadOnlyList<SellingPrice> Offers => EstimateOf(Input.Current)?.Prices ?? [];

    public SignCost? Cost => EstimateOf(Input.Current)?.Cost;

    /// <summary>The price used for the sign on screen.</summary>
    public SellingPrice? Chosen => ChosenOf(Input.Item, DraftAt(Input.Current));

    /// <summary>True while the quote is the one saved with the order, whatever the price list says now.</summary>
    public bool ShowsSavedQuote => IsAsSaved && saved!.Order.Quote.Lines.Count > 0 && !HasNewLayout(saved.Order);

    public Quote Quote => ShowsSavedQuote ? saved!.Order.Quote : WorkOutQuote();

    /// <summary>What to tell the shop about the sign on screen and, once there is one, the layout.</summary>
    public IReadOnlyList<Notice> Notices
    {
        get
        {
            // An empty sign, or one whose font is still being looked up, is no trouble yet.
            var spec = Input.Item.Spec;
            if (!HasArtwork(spec) || spec.Artwork is null && spec.Lines.Any(line => line.Font is null)
                || IsWorking && Draft is { Build.Artwork.Glyphs.Count: 0 })
                return [];
            var notices = (Draft?.Notices ?? []).Concat(Layout?.Notices ?? []).Concat(MixedColors());
            if (Failure is { } failure)
                notices = notices.Prepend(new Notice(NoticeLevel.Problem, failure));
            return notices.DistinctBy(notice => notice.Text).OrderByDescending(notice => notice.Level).ToList();
        }
    }

    public SignStep Step
    {
        get
        {
            if (!Input.Items.Any(item => HasArtwork(item.Spec)))
                return SignStep.Type;
            if (Layout is null)
                return SignStep.LayOut;
            if (HasUnsavedWork || !isPrinted)
                return SignStep.SaveAndPrint;
            if (Order!.Status is OrderStatus.Cut or OrderStatus.Delivered)
                return SignStep.StartNew;
            return isExported ? SignStep.MarkCut : SignStep.Export;
        }
    }

    /// <summary>Starts over with new input and no order.</summary>
    public void Start(SignInput input)
    {
        Reset(input);
        Recalculate(TimeSpan.Zero);
    }

    /// <summary>Opens a saved order as it was typed, with its prices and its sheets.</summary>
    public void Open(Order order)
    {
        var input = SignStart.From(order);
        Reset(input);
        saved = new SavedJob(order, input);
        isPrinted = true;
        isExported = order.Status == OrderStatus.InProduction;
        Recalculate(TimeSpan.Zero, order);
    }

    /// <summary>Goes on with work that was never saved, on its order when it has one.</summary>
    public void Resume(SignInput input, Order? order)
    {
        Reset(input);
        if (order is not null)
            saved = new SavedJob(order, SignStart.From(order));
        Recalculate(TimeSpan.Zero);
    }

    /// <param name="field">Names the box being typed in, so that a word is one step to undo.</param>
    public void Edit(Func<SignInput, SignInput> change, string? field = null)
    {
        var before = Input;
        history.Push(change(before), field);
        AfterEdit(before);
    }

    /// <summary>Shows another sign of the order. Not a step to undo.</summary>
    public void Show(int index)
    {
        if (index == Input.Current || index < 0 || index >= Input.Items.Count)
            return;
        history.Replace(Input with { Current = index });
        Changed?.Invoke();
    }

    public void Undo() => Travel(history.Undo);

    public void Redo() => Travel(history.Redo);

    /// <summary>Gives lines without a font this one, once the list of fonts is read. Not a step to undo.</summary>
    public void FillInFont(FontChoice font)
    {
        if (Input.Items.All(item => item.Spec.Lines.All(line => line.Font is not null)))
            return;
        history.Replace(Input with
        {
            Items = Input.Items.Select(item => item with
            {
                Spec = item.Spec with
                {
                    Lines = item.Spec.Lines.Select(line => line with { Font = line.Font ?? font }).ToList(),
                },
            }).ToList(),
        });
        Recalculate(TimeSpan.Zero);
        Changed?.Invoke();
    }

    /// <summary>Works everything out again, after the price list changed on another page.</summary>
    public void Refresh()
    {
        if (!IsCurrent())
            Recalculate(TimeSpan.Zero);
    }

    public SignDraft? DraftOf(SignItem item) => drafts.GetValueOrDefault(item.Key)?.Draft;

    /// <summary>Lays out every sign of the order. An edit to a sign meanwhile makes the result useless.</summary>
    /// <param name="run">Runs the work away from the window; gives back null when the person stopped it.</param>
    public async Task LayOutAsync(LayoutOptions options, Func<LayoutWork, Task<JobLayout?>> run)
    {
        DropEmptySigns();
        KeepSuggestedPrices();
        var (specs, customer, prices) = (Input.Specs, Input.Customer, session.Prices);
        IsLayingOut = true;
        Changed?.Invoke();
        try
        {
            var ownOffcuts = options with { OrderNumber = Order?.Number };
            var layout = await run((progress, cancel) =>
                session.LayOutAsync(specs, null, customer, ownOffcuts, progress, cancel));
            if (layout is null)
                return;
            laidOut = new LaidOutJob(layout, specs, customer.Kind, prices);
            (isPrinted, isExported) = (false, false);
        }
        finally
        {
            IsLayingOut = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Saves what is on screen. An order whose signs were cut already stays as it is; changed signs then
    /// become a new order.
    /// </summary>
    public Order Save()
    {
        DropEmptySigns();
        var input = Input;
        var order = saved?.Order;
        if (IsAsSaved && !HasNewLayout(order!))
            return order!;
        var wasCut = order?.Status is OrderStatus.Cut or OrderStatus.Delivered;
        if (order is null || wasCut && !order.Signs.SequenceEqual(input.Specs))
            order = session.SaveOrder(FillIn(new Order { Id = "", Number = "" }, input));
        else
            order = session.SaveOrder(FillIn(order, input));
        saved = new SavedJob(order, input);
        isPrinted = false;
        Changed?.Invoke();
        return order;
    }

    /// <summary>Call after the quote was written, which makes cutting the next step.</summary>
    public void MarkPrinted()
    {
        isPrinted = true;
        Changed?.Invoke();
    }

    public ExportResult Export(IReadOnlyList<MachineChoice> machines, string folder, bool overwrite)
    {
        if (Order is { } saving)
            session.CheckOffcuts(saving);
        var result = session.ExportCutting(Layout!, machines, folder, overwrite);
        if (!result.Succeeded)
            return result;
        isExported = true;
        if (Order is { Status: OrderStatus.Quoted or OrderStatus.Accepted } order)
            Keep(session.Orders.Save(order with { Status = OrderStatus.InProduction }));
        Changed?.Invoke();
        return result;
    }

    public void MarkCut(IReadOnlyList<OffcutProposal> kept)
    {
        Keep(session.MarkCut(Order!, Layout!, kept));
        Changed?.Invoke();
    }

    public void UndoCut()
    {
        Keep(session.UndoCut(Order!));
        Changed?.Invoke();
    }

    /// <summary>The parts of every sign, for the printed papers.</summary>
    public IReadOnlyList<SignBuild> Builds =>
        (Layout?.Signs ?? Input.Items.Select(DraftOf).OfType<SignDraft>()).Select(draft => draft.Build).ToList();

    /// <summary>
    /// The way of pricing suggested while typing stays the one used: with the true cost of the sheets another
    /// might be suggested, and the total would change under the shop's eyes.
    /// </summary>
    private void KeepSuggestedPrices()
    {
        if (Input.Items.All(item => item.Method is not null))
            return;
        history.Replace(Input with
        {
            Items = Input.Items.Select(item => item.Method is null && ChosenOf(item, DraftOf(item)) is { } chosen
                ? item with { Method = chosen.Method }
                : item).ToList(),
        });
    }

    /// <summary>The colors picked for a sheet that comes in many, over all signs of the order.</summary>
    public IReadOnlyList<string> ColorsOn(string materialId) => session.Prices.Material(materialId) is not
        { Color: MaterialChoices.ManyColors } ? [] : Input.Items
        .Where(item => item.Spec.FaceColor.Length > 0
            && MaterialChoices.FrontOf(item.Spec.Construction)?.MaterialId == materialId)
        .Select(item => item.Spec.FaceColor).Distinct().ToList();

    /// <summary>Sheets are laid out by material, which does not tell a red sheet from a blue one.</summary>
    private IEnumerable<Notice> MixedColors() => Input.Items
        .Select(item => MaterialChoices.FrontOf(item.Spec.Construction)?.MaterialId).OfType<string>().Distinct()
        .Where(id => ColorsOn(id).Count > 1)
        .Select(id => new Notice(NoticeLevel.Problem, $"Đơn có {session.Prices.Material(id)?.Name ?? id} "
            + $"{string.Join(", ", ColorsOn(id))} nhưng sẽ bị xếp chung tấm. Tách mỗi màu thành một đơn."));

    /// <summary>A tab opened and never typed in is not part of the order.</summary>
    public void DropEmptySigns()
    {
        var items = Input.Items.Where(item => HasArtwork(item.Spec)).ToList();
        if (items.Count == 0 || items.Count == Input.Items.Count)
            return;
        var current = System.Math.Max(0, items.IndexOf(Input.Item));
        history.Replace(Input with { Items = items, Current = current });
    }

    private static bool HasArtwork(SignSpec spec) =>
        spec.Artwork is not null || spec.Lines.Any(line => !string.IsNullOrWhiteSpace(line.Text));

    private void Travel(Action move)
    {
        var before = Input;
        move();
        AfterEdit(before);
    }

    private void AfterEdit(SignInput before)
    {
        if (ReferenceEquals(before, Input))
            return;
        if (!IsCurrent())
            Recalculate(pause);
        Changed?.Invoke();
    }

    private void Reset(SignInput input)
    {
        working?.Cancel();
        history = new InputHistory<SignInput>(input, clock);
        drafts.Clear();
        (laidOut, saved, isPrinted, isExported, Failure) = (null, null, false, false, null);
    }

    private void Keep(Order order) => saved = saved! with { Order = order };

    private bool IsAsSaved => saved is { } job && SameContent(job.Input, Input);

    // Which sign is shown is not part of the order, so looking at another one changes nothing.
    private static bool SameContent(SignInput a, SignInput b) => a with { Current = b.Current } == b;

    private bool IsCurrent() => Input.Items.All(item => drafts.TryGetValue(item.Key, out var drafted)
        && drafted.Spec == item.Spec && drafted.Kind == Input.Customer.Kind
        && ReferenceEquals(drafted.Prices, session.Prices));

    private void Recalculate(TimeSpan wait, Order? opened = null)
    {
        working?.Cancel();
        working = new CancellationTokenSource();
        IsWorking = true;
        Settled = CalculateAsync(wait, opened, working.Token);
    }

    private async Task CalculateAsync(TimeSpan wait, Order? opened, CancellationToken cancel)
    {
        try
        {
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancel);
            var (items, customer, prices) = (Input.Items, Input.Customer, session.Prices);
            var results = await Task.Run(() => items.Select(item => (item.Key,
                new DraftedItem(item.Spec, customer.Kind, prices, session.DraftSign(item.Spec, customer, cancel))))
                .ToList(), cancel);
            cancel.ThrowIfCancellationRequested();
            drafts.Clear();
            foreach (var (key, drafted) in results)
                drafts[key] = drafted;
            if (opened is { CutPlans.Count: > 0 })
            {
                var layout = await Task.Run(() => session.LayoutOf(opened, cancel), cancel);
                cancel.ThrowIfCancellationRequested();
                laidOut = new LaidOutJob(layout with { Plans = opened.CutPlans }, opened.Signs, customer.Kind, prices);
            }
            Failure = null;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError(error.ToString());
            Failure = "Không tính được biển này. Đổi lại chỗ vừa sửa rồi thử tiếp.";
        }
        IsWorking = false;
        Changed?.Invoke();
    }

    /// <summary>The laid out signs at the prices of the customer typed now, which may be another kind.</summary>
    private IReadOnlyList<SignDraft> PricedFor(LaidOutJob job) => job.Kind == Input.Customer.Kind
        ? job.Layout.Signs
        : job.Layout.Signs.Select(sign => sign with
        {
            Estimate = SignPricer.Reprice(sign.Build, sign.Estimate.Cost, job.Prices, Input.Customer.Kind),
        }).ToList();

    private SignEstimate? EstimateOf(int index) => DraftAt(index)?.Estimate;

    /// <summary>A sign on its share of the sheets once they are laid out, before that on its own.</summary>
    private SignDraft? DraftAt(int index) => Layout is { } layout ? layout.Signs[index] : DraftOf(Input.Items[index]);

    private static SellingPrice? ChosenOf(SignItem item, SignDraft? draft)
    {
        if (draft is not { Estimate.Prices: [var first, ..] offers })
            return null;
        if (item.Method == PriceMethod.Own)
        {
            return SignStart.SameAsOwn(item, offers) ?? first with
            {
                Method = PriceMethod.Own,
                Name = "Giá tự đặt",
                Explanation = "Số tiền xưởng tự gõ",
                UnitVnd = item.OwnPriceVnd,
            };
        }
        return offers.FirstOrDefault(offer => offer.Method == item.Method) ?? ShopSession.SuggestPrice(draft);
    }

    private Quote WorkOutQuote()
    {
        var layout = Layout;
        var signs = layout?.Signs ?? Input.Items.Select(DraftOf).OfType<SignDraft>().ToList();
        // A sum without the sign that was just typed would be a wrong one.
        if (signs.Count < Input.Items.Count || IsWorking && Input.Items.Zip(signs).Any(pair =>
            HasArtwork(pair.First.Spec) && pair.Second.Build.Artwork.Glyphs.Count == 0))
            return new Quote();
        var chosen = Input.Items.Zip(signs, (item, sign) => ChosenOf(item, sign)).ToList();
        var extras = Input.Extras.Select(extra => QuoteBuilder.Extra(extra.Name, extra.PriceVnd, extra.CostVnd))
            .ToList();
        var quote = session.QuoteFor(layout ?? new JobLayout { Signs = signs }, chosen, extras);
        return quote with { DiscountPercent = Input.DiscountPercent, VatPercent = Input.VatPercent };
    }

    private bool HasNewLayout(Order order) =>
        Layout is not null && !ReferenceEquals(order.CutPlans, laidOut!.Layout.Plans);

    private Order FillIn(Order order, SignInput input) => order with
    {
        Customer = input.Customer,
        Notes = input.Notes,
        DueOn = input.DueOn,
        Signs = input.Specs,
        Mockups = input.Mockups,
        Quote = Quote,
        UsesSamplePrices = ShowsSavedQuote ? order.UsesSamplePrices : session.Prices.IsSample,
        CutPlans = Layout?.Plans ?? [],

        // Files sent to the machine no longer match, so they have to be made again.
        Status = order.Status == OrderStatus.InProduction && order.CutPlans.Count > 0
            && (Layout is null || HasNewLayout(order)) ? OrderStatus.Accepted : order.Status,
    };
}
