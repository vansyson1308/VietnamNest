#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages;

/// <summary>The price book being edited: which table is open, what was typed, and the way back.</summary>
internal sealed class PriceEditor(PriceBook saved)
{
    private const int MostSteps = 200;

    private readonly List<PriceBook> before = [];
    private PriceTab tab;
    private CustomerKind customer;

    /// <summary>As on disk.</summary>
    public PriceBook Saved { get; private set; } = saved;

    /// <summary>With everything typed since.</summary>
    public PriceBook Draft { get; private set; } = saved;

    public PriceSheet Sheet { get; private set; } = PriceSheets.Of(PriceTab.Sheets, saved);

    public bool IsDirty => !ReferenceEquals(Draft, Saved);
    public bool CanUndo => before.Count > 0;

    public PriceTab Tab
    {
        get => tab;
        set
        {
            tab = value;
            Rebuild();
        }
    }

    /// <summary>Whose selling prices <see cref="PriceTab.Signs"/> shows.</summary>
    public CustomerKind Customer
    {
        get => customer;
        set
        {
            customer = value;
            Rebuild();
        }
    }

    public IReadOnlyList<PriceLine> Find(string search) =>
        Sheet.Lines.Where(line => PlainText.Matches(line.SearchText, search)).ToList();

    public PriceLine? Line(string id) => Sheet.Lines.FirstOrDefault(line => line.Id == id);

    /// <summary>Puts a typed text in a cell. Returns what is wrong with it, or null when it was taken.</summary>
    public string? Type(string lineId, int column, string typed)
    {
        if (Line(lineId)?.Cells[column] is not { } cell || cell.Text == typed.Trim())
            return null;
        var (book, problem) = cell.Apply(Draft, typed);
        if (book is not null)
            Change(book);
        return problem;
    }

    /// <summary>Adds a row and returns its id.</summary>
    public string Add(PriceAddition addition)
    {
        var (book, lineId) = addition.Add(Draft);
        Change(book);
        return lineId;
    }

    public void Remove(PriceLine line)
    {
        if (line.Remove is { } remove)
            Change(remove(Draft));
    }

    public void Change(PriceBook book)
    {
        before.Add(Draft);
        if (before.Count > MostSteps)
            before.RemoveAt(0);
        Draft = book;
        Rebuild();
    }

    public void Undo()
    {
        if (before.Count == 0)
            return;
        Draft = before[^1];
        before.RemoveAt(before.Count - 1);
        Rebuild();
    }

    /// <summary>Starts again from what was just saved or read.</summary>
    public void Accept(PriceBook book)
    {
        before.Clear();
        Saved = Draft = book;
        Rebuild();
    }

    private void Rebuild() => Sheet = PriceSheets.Of(tab, Draft, customer);
}
