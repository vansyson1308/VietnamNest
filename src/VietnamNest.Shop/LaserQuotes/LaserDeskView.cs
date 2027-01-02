using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>The one thing to do next; the page's main button does it.</summary>
public enum LaserStep
{
    AddFiles,

    /// <summary>Some rows have no material or thickness yet.</summary>
    ChooseMaterials,

    /// <summary>Everything is filled in, partly from file names nobody has checked.</summary>
    ConfirmGuesses,
    LayOut,
    SaveQuote,
    ExportCutting,
    MarkCut,

    /// <summary>Cut or closed: only a new quote is left to start.</summary>
    StartNew,
}

public enum RowState
{
    Ready,

    /// <summary>Filled in from the file name; the shop has not looked yet.</summary>
    Guessed,
    Reading,
    Doubtful,

    /// <summary>Something must be filled in or put right.</summary>
    Blocked,

    /// <summary>The file could not be read and is left out.</summary>
    Unreadable,
}

/// <summary>One line of the table. Lengths, weight and money are for the whole quantity.</summary>
public sealed record LaserRowView
{
    public required LaserFile File { get; init; }

    /// <summary>Null for a file that is being read or could not be.</summary>
    public LaserRow? Row { get; init; }
    public required RowState State { get; init; }

    /// <summary>What to look at or do, or empty.</summary>
    public string Problem { get; init; } = "";
    public double CutMeters { get; init; }
    public int Pierces { get; init; }
    public double WeightKg { get; init; }

    /// <summary>Cutting only, sheets left out; null when it has no price yet.</summary>
    public long? CuttingVnd { get; init; }

    /// <summary>The row's id, or the file's when it has no row.</summary>
    public string Id => Row?.Id ?? File.Id;
    public string Name => Row?.Name ?? File.Name;
}

/// <summary>Everything the laser page shows, worked out from the draft.</summary>
public sealed record LaserDeskView
{
    public IReadOnlyList<LaserRowView> Rows { get; init; } = [];
    public LaserEstimate Estimate { get; init; } = new();
    public Quote Quote { get; init; } = new();

    /// <summary>Worst first, equal ones once.</summary>
    public IReadOnlyList<Notice> Notices { get; init; } = [];
    public LaserStep Next { get; init; }

    /// <summary>One sentence beside the main button: what is missing, or what it will do.</summary>
    public string NextHint { get; init; } = "";

    /// <summary>False when the main button has to wait for something in the table.</summary>
    public bool CanDoNext { get; init; }

    /// <summary>True as soon as every row is priced, sheets laid out or not.</summary>
    public bool CanSave { get; init; }

    /// <summary>True when there is something to keep that the saved order does not have.</summary>
    public bool IsChanged { get; init; }

    /// <summary>True for an order that was cut or closed: it is shown, not edited.</summary>
    public bool IsLocked { get; init; }

    /// <summary>True while an opened order still shows the amounts it was saved with.</summary>
    public bool ShowsSavedPrices { get; init; }
    public int PieceCount { get; init; }
    public double CutMeters { get; init; }
    public int Pierces { get; init; }
    public double WeightKg { get; init; }

    /// <summary>
    /// The first notices, the last of them counting the rest when there are more. That one can be clicked,
    /// which <see cref="Notice.Glyphs"/> tells the list on screen.
    /// </summary>
    public IReadOnlyList<Notice> TopNotices(int most) => Notices.Count <= most
        ? Notices
        :
        [
            .. Notices.Take(most - 1),
            new Notice(Notices[most - 1].Level, $"Còn {Notices.Count - most + 1} điều cần xem. Bấm vào đây để đọc.")
            {
                Glyphs = [0],
            },
        ];
}
