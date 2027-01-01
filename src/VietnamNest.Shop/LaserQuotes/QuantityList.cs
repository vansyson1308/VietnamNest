using System.Globalization;
using System.Text.RegularExpressions;
using VietnamNest.Shop.Importing;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>A line copied from a customer's list: which drawing and how many.</summary>
public sealed record QuantityLine(string Name, int Quantity);

/// <summary>What pasting a list changed, and the names that fit nothing or more than one drawing.</summary>
public sealed record PasteResult(int Filled, IReadOnlyList<string> NotFound, IReadOnlyList<string> Unclear)
{
    public string Text => Filled == 0 && NotFound.Count + Unclear.Count == 0
        ? "Không thấy dòng nào có tên và số lượng. Chép hai cột tên, số lượng trong Excel rồi dán lại."
        : $"Đã điền số lượng cho {Filled} dòng."
            + Names(" Không thấy bản vẽ: ", NotFound) + Names(" Trùng tên, tự điền giúp: ", Unclear);

    private static string Names(string said, IReadOnlyList<string> names) => names.Count == 0
        ? ""
        : said + string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" và {names.Count - 3} tên khác." : ".");
}

/// <summary>Reads names and quantities out of cells copied from Excel or typed in a message.</summary>
public static partial class QuantityList
{
    private const int MostPieces = 100_000;

    public static IReadOnlyList<QuantityLine> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var rows = text.Split('\n').Select(Cells).Where(cells => cells.Length > 1).ToList();
        var (nameAt, quantityAt) = (-1, -1);
        var lines = new List<QuantityLine>();
        foreach (var cells in rows)
        {
            if (Headings(cells) is { } found)
            {
                (nameAt, quantityAt) = found;
                continue;
            }
            var quantity = quantityAt >= 0 && quantityAt < cells.Length
                ? Whole(cells[quantityAt])
                : cells.Reverse().Select(Whole).FirstOrDefault(number => number is not null);
            var name = nameAt >= 0 && nameAt < cells.Length
                ? cells[nameAt]
                : cells.FirstOrDefault(cell => cell.Any(char.IsLetter) && Whole(cell) is null);
            // A drawing may be named "1001"; a row number in front of it is then the first cell.
            name ??= cells.Length > 2 ? cells[1] : cells[0];
            if (quantity is { } count && name.Length > 0)
                lines.Add(new QuantityLine(name, count));
        }
        return lines;
    }

    /// <summary>Names as people retype them: no ending, marks, capitals, spaces or dashes.</summary>
    public static string Key(string name)
    {
        var plain = VietnameseText.Plain(name.Trim());
        foreach (var extension in DrawingImporter.Extensions)
        {
            if (plain.EndsWith(extension, StringComparison.Ordinal))
                plain = plain[..^extension.Length];
        }
        return string.Concat(plain.Where(char.IsLetterOrDigit));
    }

    /// <summary>True when the file's name is the name given, then a space or dash, then more.</summary>
    internal static bool StartsWithName(string fileName, string name)
    {
        var (longer, shorter) = (VietnameseText.Plain(fileName.Trim()), VietnameseText.Plain(name.Trim()));
        return shorter.Length > 0 && longer.Length > shorter.Length
            && longer.StartsWith(shorter, StringComparison.Ordinal) && !char.IsLetterOrDigit(longer[shorter.Length]);
    }

    private static string[] Cells(string line)
    {
        var separator = line.Contains('\t') ? TabPattern() : line.Contains(';') ? SemicolonPattern() : ColumnPattern();
        return [.. separator.Split(line.Trim('\r', ' ')).Select(cell => cell.Trim())];
    }

    private static (int Name, int Quantity)? Headings(string[] cells)
    {
        var plain = cells.Select(VietnameseText.Plain).ToList();
        var quantity = plain.FindIndex(cell => QuantityHeading().IsMatch(cell));
        if (quantity < 0 || Whole(cells[quantity]) is not null)
            return null;
        var name = plain.FindIndex(cell => NameHeading().IsMatch(cell));
        return name < 0 ? null : (name, quantity);
    }

    private static int? Whole(string cell)
    {
        var match = CountPattern().Match(VietnameseText.Plain(cell));
        return match.Success
            && int.TryParse(match.Groups[1].Value.Replace(".", "").Replace(",", ""), NumberStyles.None,
                CultureInfo.InvariantCulture, out var count) && count is > 0 and <= MostPieces
            ? count
            : null;
    }

    [GeneratedRegex(@"\t", RegexOptions.CultureInvariant)]
    private static partial Regex TabPattern();

    [GeneratedRegex(";", RegexOptions.CultureInvariant)]
    private static partial Regex SemicolonPattern();

    [GeneratedRegex(@"\s{2,}|\s*[:=]\s*|\s+x?\s*(?=\d+\s*(?:cai|cái|tam|tấm|bo|bộ|pcs)?\s*$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColumnPattern();

    [GeneratedRegex(@"^(?:sl|so luong|qty|quantity|so cai)\b", RegexOptions.CultureInvariant)]
    private static partial Regex QuantityHeading();

    [GeneratedRegex(@"\b(?:ten|ma|chi tiet|ban ve|file|name|part)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NameHeading();

    // "1.000" is a thousand pieces here; "2.5" is a length, not a count.
    [GeneratedRegex(@"^(\d{1,3}(?:[.,]\d{3})+|\d+)(?:[.,]0{1,2})?\s*(?:cai|chiec|tam|bo|pcs|pc|con|mieng)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex CountPattern();
}
