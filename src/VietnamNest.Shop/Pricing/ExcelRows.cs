using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace VietnamNest.Shop.Pricing;

/// <summary>One cell of an imported price list that could not be used.</summary>
public sealed record ImportProblem(string Sheet, int Row, string Column, string Text)
{
    /// <summary>"Trang Tấm, dòng 5, cột Dày (mm): ...".</summary>
    public string Message => Row == 0
        ? $"Trang {Sheet}: {Text}"
        : $"Trang {Sheet}, dòng {Row}{(Column.Length > 0 ? $", cột {Column}" : "")}: {Text}";
}

/// <summary>One sheet of a price workbook: its name and its column titles in order.</summary>
internal sealed record ExcelSheet(string Name, params string[] Columns)
{
    /// <summary>Writes the titles and rows. Numbers stay numbers, so the shop can use formulas on them.</summary>
    public void Write(XLWorkbook workbook, IEnumerable<object?[]> rows)
    {
        var sheet = workbook.Worksheets.Add(Name);
        for (var column = 0; column < Columns.Length; column++)
        {
            var title = sheet.Cell(1, column + 1);
            title.Value = Columns[column];
            title.Style.Font.Bold = true;
            title.Style.Alignment.WrapText = true;
            sheet.Column(column + 1).Width = column <= 1 ? 30 : 16;
        }
        sheet.SheetView.FreezeRows(1);
        var line = 2;
        foreach (var row in rows)
        {
            for (var column = 0; column < row.Length; column++)
                Write(sheet.Cell(line, column + 1), row[column]);
            line++;
        }
    }

    public IReadOnlyList<ExcelRow> Read(XLWorkbook workbook, List<ImportProblem> problems)
    {
        if (!workbook.TryGetWorksheet(Name, out var sheet))
        {
            problems.Add(new ImportProblem(Name, 0, "",
                "không có trang này trong file. Xuất bảng giá ra file mới rồi sửa."));
            return [];
        }
        var columns = FindColumns(sheet, problems);
        if (columns.Count < Columns.Length)
            return [];
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        return Enumerable.Range(2, Math.Max(0, last - 1))
            .Where(row => columns.Values.Any(column => !sheet.Cell(row, column).IsEmpty()))
            .Select(row => new ExcelRow(sheet, row, columns, problems)).ToList();
    }

    private Dictionary<string, int> FindColumns(IXLWorksheet sheet, List<ImportProblem> problems)
    {
        var titles = sheet.Row(1).CellsUsed().ToLookup(cell => cell.GetString().Normalize().Trim(),
            cell => cell.Address.ColumnNumber, StringComparer.OrdinalIgnoreCase);
        foreach (var missing in Columns.Where(column => !titles.Contains(column)))
        {
            problems.Add(new ImportProblem(Name, 1, missing,
                "thiếu cột này. Giữ nguyên dòng tiêu đề như file đã xuất."));
        }
        return Columns.Where(titles.Contains).ToDictionary(column => column, column => titles[column].First());
    }

    private static void Write(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case string text:
                cell.Value = text;
                break;
            case long money:
                cell.Value = (double)money;
                cell.Style.NumberFormat.Format = "#,##0";
                break;
            default:
                cell.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                break;
        }
    }
}

/// <summary>Reads one row's cells, noting every wrong one instead of stopping at the first.</summary>
internal sealed partial class ExcelRow(IXLWorksheet sheet, int row, Dictionary<string, int> columns,
    List<ImportProblem> problems)
{
    private const double LargestMoney = 1e12;
    private const double LargestNumber = 1e6;

    public int Number => row;

    /// <summary>The cell's text, or a problem when it must be filled and is not.</summary>
    public string Text(string column, bool required = true)
    {
        var text = TextOf(column);
        if (required && text.Length == 0)
            Report(column, "đang để trống. Điền vào ô này.");
        return text;
    }

    /// <summary>A whole number of dong; an empty cell is zero.</summary>
    public long Money(string column)
    {
        if (Value(column) is { } number)
            return (long)Checked(column, Math.Round(number, MidpointRounding.AwayFromZero), 0, LargestMoney);
        var text = MoneyWords().Replace(TextOf(column), "");
        if (text.Length == 0)
            return 0;
        if (!GroupedNumber().IsMatch(text))
            return (long)Wrong(column, "không phải số tiền. Ghi dạng 1.250.000 hoặc 1250000.");
        return (long)Checked(column, double.Parse(text.Replace(".", "").Replace(",", ""), CultureInfo.InvariantCulture),
            0, LargestMoney);
    }

    /// <summary>A measure or a percentage, with a point or a comma; null when the cell is empty.</summary>
    public double? Measure(string column, double least = 0, double most = LargestNumber)
    {
        if (Value(column) is { } number)
            return Checked(column, number, least, most);
        var text = TextOf(column);
        if (text.Length == 0)
            return null;
        return double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var parsed)
            ? Checked(column, parsed, least, most)
            : Wrong(column, "không phải số. Ghi dạng 2.8 hoặc 2,8.");
    }

    public double RequiredMeasure(string column, double least = 0, double most = LargestNumber)
    {
        if (TextOf(column).Length == 0)
            Report(column, "đang để trống. Điền số vào ô này.");
        return Measure(column, least, most) ?? 0;
    }

    public bool YesNo(string column)
    {
        var text = TextOf(column).ToLowerInvariant();
        if (text is not ("có" or "không" or ""))
            Report(column, $"“{text}” không hiểu được. Ghi “có” hoặc “không”.");
        return text == "có";
    }

    /// <summary>One of a fixed list of names.</summary>
    public T Choice<T>(string column, IEnumerable<T> choices, Func<T, string> nameOf) where T : struct
    {
        var text = TextOf(column);
        foreach (var choice in choices)
        {
            if (string.Equals(nameOf(choice), text, StringComparison.OrdinalIgnoreCase))
                return choice;
        }
        Report(column, $"“{text}” không có trong danh sách: {string.Join(", ", choices.Select(nameOf))}.");
        return default;
    }

    /// <summary>Names from a fixed list with commas between them; an empty cell is none.</summary>
    public IReadOnlyList<T> Choices<T>(string column, IReadOnlyList<T> choices, Func<T, string> nameOf)
    {
        var chosen = new List<T>();
        var names = TextOf(column).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var name in names)
        {
            var at = choices.ToList().FindIndex(choice =>
                string.Equals(nameOf(choice), name, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                chosen.Add(choices[at]);
            else
                Report(column, $"“{name}” không có trong danh sách: {string.Join(", ", choices.Select(nameOf))}.");
        }
        return chosen;
    }

    /// <summary>A cell read twice is reported once.</summary>
    public void Report(string column, string text)
    {
        var problem = new ImportProblem(sheet.Name, row, column, text);
        if (!problems.Contains(problem))
            problems.Add(problem);
    }

    private double? Value(string column) =>
        Cell(column) is { DataType: XLDataType.Number } cell ? cell.GetDouble() : null;

    private string TextOf(string column) => Cell(column).GetString().Normalize().Trim();

    private IXLCell Cell(string column) => sheet.Cell(row, columns[column]);

    private double Checked(string column, double number, double least, double most) => number >= least && number <= most
        ? number
        : Wrong(column, $"phải từ {PriceText.Number(least)} đến {PriceText.Number(most)}.");

    private double Wrong(string column, string advice)
    {
        Report(column, $"“{TextOf(column)}” {advice}");
        return 0;
    }

    [GeneratedRegex(@"\s|đ|₫|vnd", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MoneyWords();

    [GeneratedRegex(@"^(\d+|\d{1,3}(\.\d{3})+|\d{1,3}(,\d{3})+)$", RegexOptions.CultureInvariant)]
    private static partial Regex GroupedNumber();
}
