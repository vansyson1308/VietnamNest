using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Storage;

/// <summary>What pressing "Đã cắt" did to the shelf, so it can be undone.</summary>
public sealed record CutRecord(string OrderNumber, DateTime At, IReadOnlyList<string> AddedIds,
    IReadOnlyList<string> UsedIds);

/// <summary>The shelf as saved. Codes are written on the pieces, so none is ever used twice.</summary>
public sealed record OffcutShelf
{
    public int Version { get; init; } = 1;
    public int LastNumber { get; init; }
    public IReadOnlyList<Offcut> Items { get; init; } = [];
    public IReadOnlyList<CutRecord> Cuts { get; init; } = [];
}

/// <summary>The leftover pieces on the shelf: added when a sheet is cut, held for an order, then used.</summary>
public sealed class OffcutStore(ShopFolder folder)
{
    private const int NewestVersion = 1;

    private readonly JsonStore<OffcutShelf> store =
        new(folder, folder.OffcutFile, () => new OffcutShelf(), shelf => shelf.Version, NewestVersion);

    /// <summary>Carries the last number given out over to a shelf that is about to replace this one.</summary>
    internal static void KeepCounting(string current, string replacement)
    {
        // A shelf that cannot be read is left as it is, to be dealt with when it is opened.
        var shelf = File.Exists(replacement) ? TryRead(replacement) : new OffcutShelf();
        if (shelf is not null && TryRead(current) is { } now && now.LastNumber > shelf.LastNumber)
            ShopJson.Write(replacement, shelf with { LastNumber = now.LastNumber }, keepBackup: false);
    }

    private static OffcutShelf? TryRead(string path)
    {
        try
        {
            return ShopJson.Read<OffcutShelf>(path, shelf => shelf.Version, NewestVersion);
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    /// <summary>Every piece ever shelved, used ones included.</summary>
    public Loaded<OffcutShelf> Load() => store.Load();

    /// <summary>Pieces an order may plan on: not used, and not held by another order.</summary>
    public IReadOnlyList<Offcut> Available(string materialId, string? forOrder = null) => Load().Value.Items
        .Where(item => item.MaterialId == materialId && item.UsedAt is null
            && (item.ReservedBy is null || item.ReservedBy == forOrder))
        .OrderBy(item => item.Shape.Area).ToList();

    /// <summary>
    /// Records that an order's sheets were cut: the offcuts it used leave the shelf and the leftovers
    /// kept go on it. Refuses a second press for the same order.
    /// </summary>
    public IReadOnlyList<Offcut> MarkCut(string orderNumber, IReadOnlyList<CutPlan> plans,
        IReadOnlyList<OffcutProposal> kept) => store.Change(shelf =>
    {
        if (shelf.Cuts.Any(cut => cut.OrderNumber == orderNumber))
            throw Conflict($"Đơn {orderNumber} đã bấm Đã cắt rồi. Muốn làm lại thì hoàn tác trước.");
        var used = plans.SelectMany(plan => plan.Sheets).Select(sheet => sheet.Stock.OffcutId)
            .OfType<string>().Distinct().ToList();
        foreach (var id in used)
            RequireFree(ItemOf(shelf, id), orderNumber);
        var added = kept.Select((piece, index) => ToOffcut(piece, shelf.LastNumber + index + 1, orderNumber)).ToList();
        var items = shelf.Items.Select(item => used.Contains(item.Id)
            ? item with { UsedAt = folder.Now, ReservedBy = orderNumber }
            : item);
        var record = new CutRecord(orderNumber, folder.Now, added.Select(item => item.Id).ToList(), used);
        var changed = shelf with
        {
            LastNumber = shelf.LastNumber + added.Count,
            Items = [.. items, .. added],
            Cuts = [.. shelf.Cuts, record],
        };
        return (changed, (IReadOnlyList<Offcut>)added);
    });

    /// <summary>
    /// Takes "Đã cắt" back: its leftovers leave the shelf and the offcuts it used return, still held for
    /// the order. Refuses when another order already counts on one of the leftovers.
    /// </summary>
    public void UndoCut(string orderNumber) => store.Change(shelf =>
    {
        var record = shelf.Cuts.FirstOrDefault(cut => cut.OrderNumber == orderNumber)
            ?? throw Conflict($"Đơn {orderNumber} chưa bấm Đã cắt, không có gì để hoàn tác.");
        foreach (var item in shelf.Items.Where(item => record.AddedIds.Contains(item.Id)))
            RequireFree(item, orderNumber);
        var items = shelf.Items.Where(item => !record.AddedIds.Contains(item.Id))
            .Select(item => record.UsedIds.Contains(item.Id) ? item with { UsedAt = null } : item);
        var changed = shelf with { Items = items.ToList(), Cuts = shelf.Cuts.Where(cut => cut != record).ToList() };
        return (changed, true);
    });

    /// <summary>Puts a piece measured by hand on the shelf.</summary>
    public Offcut Add(string materialId, Shapes.Region shape, string place = "",
        string color = "") => store.Change(shelf =>
    {
        var number = shelf.LastNumber + 1;
        var item = new Offcut
        {
            Id = NewId(),
            Code = CodeOf(number),
            MaterialId = materialId,
            Color = SheetColors.Key(color),
            Shape = shape.Move(-shape.MinX, -shape.MinY),
            CreatedAt = folder.Now,
            Shelf = place,
        };
        return (shelf with { LastNumber = number, Items = [.. shelf.Items, item] }, item);
    });

    public bool AreAvailable(IReadOnlyCollection<string> ids, string? orderNumber)
    {
        var free = Load().Value.Items.Where(item => item.UsedAt is null
            && (item.ReservedBy is null || item.ReservedBy == orderNumber)).Select(item => item.Id).ToHashSet();
        return ids.All(free.Contains);
    }

    /// <exception cref="ShopDataException">One of them is used, held by another order or gone.</exception>
    public void RequireAvailable(IReadOnlyCollection<string> ids, string? orderNumber)
    {
        if (ids.Count == 0)
            return;
        var shelf = Load().Value;
        foreach (var id in ids)
            RequireFree(ItemOf(shelf, id), orderNumber);
    }

    /// <summary>Holds exactly these pieces for an order and frees others it held and has not cut.</summary>
    public void HoldOnly(IReadOnlyCollection<string> ids, string orderNumber)
    {
        // Most orders use no leftover, and then the shelf need not be written.
        var held = Load().Value.Items.Where(item => item.ReservedBy == orderNumber && item.UsedAt is null)
            .Select(item => item.Id).ToHashSet();
        if (held.SetEquals(ids))
            return;
        store.Change(shelf =>
        {
            foreach (var id in ids)
                RequireFree(ItemOf(shelf, id), orderNumber);
            var items = shelf.Items.Select(item => ids.Contains(item.Id) ? item with { ReservedBy = orderNumber }
                : item.ReservedBy == orderNumber && item.UsedAt is null ? item with { ReservedBy = null }
                : item).ToList();
            return (shelf with { Items = items }, true);
        });
    }

    public void Reserve(string id, string orderNumber) => Update(id, item =>
    {
        RequireFree(item, orderNumber);
        return item with { ReservedBy = orderNumber };
    });

    /// <summary>Frees every piece an order holds and has not cut.</summary>
    public void ReleaseAll(string orderNumber) => store.Change(shelf => (shelf with
    {
        Items = shelf.Items.Select(item => item.ReservedBy == orderNumber && item.UsedAt is null
            ? item with { ReservedBy = null }
            : item).ToList(),
    }, true));

    public void Release(string id) => Update(id, item =>
    {
        RequireNotUsed(item);
        return item with { ReservedBy = null };
    });

    /// <summary>Used up or thrown away outside an order.</summary>
    public void MarkUsed(string id) => Update(id, item =>
    {
        RequireFree(item, null);
        return item with { UsedAt = folder.Now };
    });

    /// <summary>Takes <see cref="MarkUsed"/> back. A piece an order cut comes back only with that order.</summary>
    public void PutBack(string id) => store.Change(shelf =>
    {
        var item = ItemOf(shelf, id);
        if (shelf.Cuts.FirstOrDefault(cut => cut.UsedIds.Contains(id)) is { } usedBy)
        {
            throw Conflict($"Tấm thừa {item.Code} đã cắt cho đơn {usedBy.OrderNumber}. "
                + "Muốn lấy lại thì hoàn tác Đã cắt ở đơn đó.");
        }
        return (shelf with { Items = Replace(shelf, id, item with { UsedAt = null }) }, true);
    });

    public void MoveTo(string id, string place) => Update(id, item => item with { Shelf = place });

    /// <summary>The piece as stock to plan on, priced by its share of a full sheet.</summary>
    public static SheetStock ToStock(Offcut offcut, PriceBook prices) => new()
    {
        Id = offcut.Id,
        Name = offcut.Code,
        MaterialId = offcut.MaterialId,
        Color = offcut.Color,
        LengthMm = offcut.Shape.Width,
        WidthMm = offcut.Shape.Height,
        Quantity = 1,
        PriceVnd = prices.Material(offcut.MaterialId) is { } material
            ? SheetPricing.ValueOf(material, offcut.Shape.Area)
            : 0,
        OffcutId = offcut.Id,
        Outline = IsRectangle(offcut.Shape) ? null : offcut.Shape,
    };

    private void Update(string id, Func<Offcut, Offcut> update) => store.Change(shelf =>
    {
        var changed = update(ItemOf(shelf, id));
        return (shelf with { Items = Replace(shelf, id, changed) }, true);
    });

    private static List<Offcut> Replace(OffcutShelf shelf, string id, Offcut changed) =>
        shelf.Items.Select(item => item.Id == id ? changed : item).ToList();

    private Offcut ToOffcut(OffcutProposal piece, int number, string orderNumber) => new()
    {
        Id = NewId(),
        Code = CodeOf(number),
        MaterialId = piece.MaterialId,
        Color = piece.Color,
        Shape = piece.Shape,
        CreatedAt = folder.Now,
        FromOrder = orderNumber,
    };

    private static string NewId() => Guid.NewGuid().ToString("N");

    private static string CodeOf(int number) => $"T-{number:000}";

    private static bool IsRectangle(Shapes.Region shape) =>
        shape.Paths.Count == 1 && Math.Abs(shape.Area - shape.Width * shape.Height) < 1;

    private static Offcut ItemOf(OffcutShelf shelf, string id) => shelf.Items.FirstOrDefault(item => item.Id == id)
        ?? throw Conflict("Tấm thừa này không còn trong kho. Mở lại danh sách tấm thừa rồi chọn tấm khác.");

    private static void RequireFree(Offcut item, string? orderNumber)
    {
        RequireNotUsed(item);
        if (item.ReservedBy is { } holder && holder != orderNumber)
        {
            throw Conflict($"Tấm thừa {item.Code} đang giữ cho đơn {holder}. "
                + "Xếp tấm lại để dùng tấm khác, hoặc nhả tấm này ở Kho tấm thừa.");
        }
    }

    private static void RequireNotUsed(Offcut item)
    {
        if (item.UsedAt is { } used)
            throw Conflict($"Tấm thừa {item.Code} đã dùng ngày {used:dd}/{used:MM}/{used:yyyy}. Chọn tấm khác.");
    }

    private static ShopDataException Conflict(string message) => new(DataFault.Conflict, message);
}
