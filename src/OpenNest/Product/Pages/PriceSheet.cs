#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages;

/// <summary>A table column: its title, and a width or a share of what is left.</summary>
internal sealed record PriceColumn(string Header, int Width, int Fill = 0, bool IsRight = true);

/// <summary>One cell: what it shows, and how a typed text changes the price book.</summary>
internal abstract record PriceCell
{
    public static PriceCell Blank { get; } = new FixedCell("");

    public abstract string Text { get; }
    public virtual bool IsEditable => true;

    /// <summary>A sample number nobody has published: the shop has to put it right first.</summary>
    public bool IsGuess { get; init; }

    /// <summary>The book with the typed value in it, or why the text cannot be used.</summary>
    public abstract (PriceBook? Book, string? Problem) Apply(PriceBook book, string typed);
}

internal sealed record FixedCell(string Shown) : PriceCell
{
    public override string Text => Shown;
    public override bool IsEditable => false;
    public override (PriceBook? Book, string? Problem) Apply(PriceBook book, string typed) =>
        (null, "Ô này app tự tính.");
}

internal sealed record TextCell(string Value, Func<PriceBook, string, PriceBook> Set) : PriceCell
{
    public override string Text => Value;

    public override (PriceBook? Book, string? Problem) Apply(PriceBook book, string typed) => typed.Trim().Length == 0
        ? (null, "Tên không được để trống.")
        : (Set(book, typed.Trim()), null);
}

/// <summary>Money. Blank stands for zero, which everywhere in the book means "no such price".</summary>
internal sealed record MoneyCell(long Value, Func<PriceBook, long, PriceBook> Set) : PriceCell
{
    public override string Text => Value == 0 ? "" : MoneyText.Format(Value);

    public override (PriceBook? Book, string? Problem) Apply(PriceBook book, string typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
            return (Set(book, 0), null);
        return MoneyText.Parse(typed) is { } amount
            ? (Set(book, amount), null)
            : (null, "Gõ số tiền, ví dụ 1500000, 1.5tr hoặc 250k.");
    }
}

internal sealed record NumberCell(double? Value, double Minimum, double Maximum, Func<PriceBook, double?,
    PriceBook> Set)
    : PriceCell
{
    public bool MayBeEmpty { get; init; }
    public int Decimals { get; init; } = 2;

    /// <summary>Zero shows as blank: not known.</summary>
    public bool ZeroIsBlank { get; init; }

    public override string Text => Value is not { } value || (ZeroIsBlank && value == 0)
        ? ""
        : NumberText.Format(value, Decimals);

    public override (PriceBook? Book, string? Problem) Apply(PriceBook book, string typed)
    {
        if (string.IsNullOrWhiteSpace(typed) && (MayBeEmpty || ZeroIsBlank))
            return (Set(book, MayBeEmpty ? null : 0), null);
        if (NumberText.Parse(typed) is not { } number)
            return (null, "Chỉ gõ số, ví dụ 12.5");
        return number < Minimum || number > Maximum
            ? (null, $"Gõ số từ {NumberText.Format(Minimum, Decimals)} đến {NumberText.Format(Maximum, Decimals)}.")
            : (Set(book, number), null);
    }
}

/// <summary>One row, and how to take it out of the book when that makes sense.</summary>
internal sealed record PriceLine(string Id, IReadOnlyList<PriceCell> Cells)
{
    public Func<PriceBook, PriceBook>? Remove { get; init; }

    /// <summary>A row that names the ones under it.</summary>
    public bool IsHeading { get; init; }

    public string SearchText => string.Join(" ", Cells.Select(cell => cell.Text));
}

/// <summary>Something "Thêm dòng" can add. The new row's id comes back, to be selected.</summary>
internal sealed record PriceAddition(string Name, Func<PriceBook, (PriceBook Book, string LineId)> Add)
{
    /// <summary>Offered only while a row whose id starts like this is selected; null for always.</summary>
    public string? ForLine { get; init; }
}

/// <summary>One tab of the price book as a table. Made again after every change.</summary>
internal sealed record PriceSheet(IReadOnlyList<PriceColumn> Columns, IReadOnlyList<PriceLine> Lines)
{
    public IReadOnlyList<PriceAddition> Additions { get; init; } = [];

    /// <summary>One sentence above the table on what the numbers mean.</summary>
    public string Hint { get; init; } = "";
}
