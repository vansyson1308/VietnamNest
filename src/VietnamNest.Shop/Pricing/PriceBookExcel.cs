using ClosedXML.Excel;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>An imported price book, or every cell that kept it from being read.</summary>
public sealed record PriceImport(PriceBook? Book, IReadOnlyList<ImportProblem> Problems);

/// <summary>The price book as an Excel file the shop can edit and bring back.</summary>
public static class PriceBookExcel
{
    private const string Yes = "có";
    private const string No = "không";

    private static readonly MaterialFamily[] Families = Enum.GetValues<MaterialFamily>();
    private static readonly RateUnit[] Units = Enum.GetValues<RateUnit>();
    private static readonly string[] Constructions = [.. SignConstructions.Defaults().Select(kind => kind.Id)];

    private static readonly ExcelSheet General = new("Chung", "Mục", "Giá trị");

    private static readonly ExcelSheet Materials = new("Tấm", "Mã", "Tên", "Loại", "Dày (mm)", "Màu",
        "Khối lượng riêng (g/cm³)", "Giá theo kg (đ)", "Xoay được", "Khổ rộng (mm)", "Khổ dài (mm)", "Giá tấm (đ)");

    private static readonly ExcelSheet Returns = new("Thành chữ", "Mã", "Tên", "Dày (mm)", "Cắt từ tấm (mã)",
        "Cao (mm)", "Giá mỗi mét (đ)");

    private static readonly ExcelSheet Leds = new("LED", "Mã", "Tên", "Dài (mm)", "Rộng (mm)", "Công suất (W)",
        "Số module mỗi nhánh", "Giá (đ)");

    private static readonly ExcelSheet Supplies = new("Nguồn", "Mã", "Tên", "Công suất ghi trên vỏ (W)",
        "Tải cho phép (W)", "Giá (đ)");

    private static readonly ExcelSheet Work = new("Công", "Mã", "Tên", "Tính theo", "Chi phí (đ)",
        "Chỉ cho kiểu chữ (mã)", "Chỉ cho vật liệu");
    private static readonly ExcelSheet RetailSigns = SignSheet("Giá khách");
    private static readonly ExcelSheet TradeSigns = SignSheet("Giá thợ");

    private static readonly ExcelSheet CutRates = new("Giá cắt", "Loại", "Dày (mm)", "Giá mỗi mét (đ)",
        "Giá mỗi lỗ (đ)", "Tốc độ (m/phút)", "Thời gian mồi (giây)");

    private static readonly ExcelSheet Discounts = new("Chiết khấu", "Đơn từ (đ)", "Giảm (%)");

    /// <summary>The single values on the first sheet, in the order they are written.</summary>
    private static readonly GeneralItem[] GeneralItems =
    [
        GeneralItem.Money("Giá tối thiểu một đơn (đ)", book => book.MinimumJobVnd,
            (book, value) => book with { MinimumJobVnd = value }),
        GeneralItem.Measure("Lấy gấp thêm (%)", 0, 1000, book => book.RushPercent,
            (book, value) => book with { RushPercent = value }),
        GeneralItem.Measure("Hao hụt tấm (%)", 0, 1000, book => book.WastePercent,
            (book, value) => book with { WastePercent = value }),
        GeneralItem.Measure("Cộng thêm vào giá tấm khi bán (%)", 0, 1000, book => book.MaterialMarkupPercent,
            (book, value) => book with { MaterialMarkupPercent = value }),
        GeneralItem.Measure("Chi phí chung trên công và giờ máy (%)", 0, 1000, book => book.OverheadPercent,
            (book, value) => book with { OverheadPercent = value }),
        GeneralItem.Measure("Lãi mong muốn trên giá bán (%)", 0, 95, book => book.TargetMarginPercent,
            (book, value) => book with { TargetMarginPercent = value }),
        GeneralItem.Measure("Hệ số giờ máy", 1, 20, book => book.MachineTimeFactor,
            (book, value) => book with { MachineTimeFactor = value }),
        GeneralItem.Money("Làm tròn giá biển đến (đ)", book => book.RoundToVnd,
            (book, value) => book with { RoundToVnd = Math.Max(1, value) }),
        GeneralItem.Money("Giá nền biển mỗi m², khách (đ)", book => book.RetailPanelPerSquareMeterVnd,
            (book, value) => book with { RetailPanelPerSquareMeterVnd = value }),
        GeneralItem.Money("Giá nền biển mỗi m², thợ (đ)", book => book.TradePanelPerSquareMeterVnd,
            (book, value) => book with { TradePanelPerSquareMeterVnd = value }),
        new("Thuế GTGT (%), để trống là không tách thuế", book => book.VatPercent, ReadVat),
    ];

    public static void Export(PriceBook book, string path) => Storage.AtomicFile.Write(path, stream =>
    {
        using var workbook = ToWorkbook(book);
        // Saving a workbook reads the stream back, which a file opened for writing does not allow.
        using var memory = new MemoryStream();
        workbook.SaveAs(memory);
        memory.WriteTo(stream);
    }, keepBackup: false);

    /// <summary>Reads a file this app exported and the shop edited. Any wrong cell leaves the book out.</summary>
    public static PriceImport Import(string path)
    {
        try
        {
            // Shared, so a file still open in Excel can be read.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var workbook = new XLWorkbook(stream);
            return FromWorkbook(workbook);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return new PriceImport(null, [new ImportProblem(Path.GetFileName(path), 0, "",
                "không mở được. Chọn file .xlsx đã xuất từ app, và đóng file nếu Excel đang giữ.")]);
        }
    }

    private static ExcelSheet SignSheet(string name) => new(name, "Mã kiểu chữ", "Giá mỗi m² khung bao (đ)",
        "Giá mỗi cm cao (đ)", "Giá mỗi m² mặt và thành (đ)", "Giá chữ chưa gồm nguồn", "Chữ cao từ (mm)",
        "Chữ cao dưới (mm)", "Giá mỗi chữ (đ)");

    private static XLWorkbook ToWorkbook(PriceBook book)
    {
        var workbook = new XLWorkbook();
        General.Write(workbook, GeneralItems.Select(item => new[] { item.Name, item.Get(book) }));
        Materials.Write(workbook, book.Materials.SelectMany(ToRows));
        Returns.Write(workbook, book.Returns.SelectMany(ToRows));
        Leds.Write(workbook, book.LedModules.Select(led => new object?[]
            { led.Id, led.Name, led.LengthMm, led.WidthMm, led.Watts, led.MaxPerRun, led.PriceVnd }));
        Supplies.Write(workbook, book.PowerSupplies.Select(supply => new object?[]
            { supply.Id, supply.Name, supply.RatedWatts, supply.UsableWatts, supply.PriceVnd }));
        Work.Write(workbook, book.Work.Select(rate => new object?[]
        {
            rate.Id, rate.Name, PriceText.Name(rate.Unit), rate.CostVnd, string.Join(", ", rate.Constructions),
            string.Join(", ", rate.Families.Select(PriceText.Name)),
        }));
        RetailSigns.Write(workbook, book.RetailSigns.SelectMany(ToRows));
        TradeSigns.Write(workbook, book.TradeSigns.SelectMany(ToRows));
        CutRates.Write(workbook, book.CutRates.Select(rate => new object?[]
        {
            PriceText.Name(rate.Family), rate.ThicknessMm, rate.PerMeterVnd, rate.PerPierceVnd, rate.MetersPerMinute,
            rate.PierceSeconds,
        }));
        Discounts.Write(workbook, book.Discounts.Select(tier => new object?[] { tier.FromVnd, tier.Percent }));
        return workbook;
    }

    private static PriceImport FromWorkbook(XLWorkbook workbook)
    {
        var problems = new List<ImportProblem>();
        var book = ReadGeneral(General.Read(workbook, problems), problems) with
        {
            IsSample = false,
            Materials = ReadMaterials(Materials.Read(workbook, problems)),
            Returns = ReadReturns(Returns.Read(workbook, problems)),
            LedModules = ReadSingles(Leds.Read(workbook, problems), ReadLed),
            PowerSupplies = ReadSingles(Supplies.Read(workbook, problems), ReadSupply),
            Work = ReadSingles(Work.Read(workbook, problems), ReadWork),
            RetailSigns = ReadSigns(RetailSigns.Read(workbook, problems)),
            TradeSigns = ReadSigns(TradeSigns.Read(workbook, problems)),
            CutRates = ReadCutRates(CutRates.Read(workbook, problems)),
            Discounts = Discounts.Read(workbook, problems)
                .Select(row => new DiscountTier(row.Money("Đơn từ (đ)"), row.RequiredMeasure("Giảm (%)", 0, 100)))
                .ToList(),
        };
        CheckReturnSheets(book, problems);
        return new PriceImport(problems.Count == 0 ? book : null, problems);
    }

    private static PriceBook ReadGeneral(IReadOnlyList<ExcelRow> rows, List<ImportProblem> problems)
    {
        var book = new PriceBook();
        foreach (var item in GeneralItems)
        {
            if (rows.FirstOrDefault(row => row.Text("Mục", required: false) == item.Name) is { } row)
                book = item.Set(book, row, "Giá trị");
            else if (rows.Count > 0)
                problems.Add(new ImportProblem(General.Name, 0, "", $"thiếu dòng “{item.Name}”."));
        }
        return book;
    }

    private static PriceBook ReadVat(PriceBook book, ExcelRow row, string column)
    {
        var percent = row.Measure(column, 0, 100);
        if (percent is not (null or 0 or 8 or 10))
            row.Report(column, "thuế chỉ nhận 0, 8, 10 hoặc để trống.");
        return book with { VatPercent = (int?)percent };
    }

    private static IEnumerable<object?[]> ToRows(SheetMaterial material)
    {
        var sizes = material.Sizes.Count == 0 ? [null] : material.Sizes.ToArray<SheetSize?>();
        return sizes.Select(size => new object?[]
        {
            material.Id, material.Name, PriceText.Name(material.Family), material.ThicknessMm, material.Color,
            material.Density, material.PricePerKgVnd, material.PartsMayTurn ? Yes : No, size?.WidthMm, size?.LengthMm,
            size?.PriceVnd,
        });
    }

    private static List<SheetMaterial> ReadMaterials(IReadOnlyList<ExcelRow> rows) => ReadGroups(rows, "Mã",
        row => new SheetMaterial
        {
            Id = row.Text("Mã"),
            Name = row.Text("Tên"),
            Family = row.Choice("Loại", Families, PriceText.Name),
            ThicknessMm = row.RequiredMeasure("Dày (mm)", 0.05, 500),
            Color = row.Text("Màu", required: false),
            Density = row.Measure("Khối lượng riêng (g/cm³)", 0, 25) ?? 0,
            PricePerKgVnd = row.Money("Giá theo kg (đ)"),
            PartsMayTurn = row.YesNo("Xoay được"),
        },
        row => row.Measure("Khổ rộng (mm)") is null && row.Measure("Khổ dài (mm)") is null
            ? null
            : new SheetSize(row.RequiredMeasure("Khổ rộng (mm)", 10), row.RequiredMeasure("Khổ dài (mm)", 10),
                row.Money("Giá tấm (đ)")),
        (material, sizes) => material with { Sizes = sizes });

    private static IEnumerable<object?[]> ToRows(ReturnMaterial sides)
    {
        var heights = sides.Heights.Count == 0 ? [null] : sides.Heights.ToArray<ReturnHeight?>();
        return heights.Select(height => new object?[]
        {
            sides.Id, sides.Name, sides.ThicknessMm, sides.SheetMaterialId, height?.HeightMm,
            height?.PricePerMeterVnd,
        });
    }

    private static List<ReturnMaterial> ReadReturns(IReadOnlyList<ExcelRow> rows) => ReadGroups(rows, "Mã",
        row => new ReturnMaterial
        {
            Id = row.Text("Mã"),
            Name = row.Text("Tên"),
            ThicknessMm = row.Measure("Dày (mm)", 0, 100) ?? 0,
            SheetMaterialId = row.Text("Cắt từ tấm (mã)", required: false) is { Length: > 0 } id ? id : null,
        },
        row => row.Measure("Cao (mm)", 1, 2000) is { } height
            ? new ReturnHeight(height, row.Money("Giá mỗi mét (đ)"))
            : null,
        (sides, heights) => sides with { Heights = heights });

    private static IEnumerable<object?[]> ToRows(SignPrices prices)
    {
        var tiers = prices.PerLetter.Count == 0 ? [null] : prices.PerLetter.ToArray<LetterTier?>();
        return tiers.Select(tier => new object?[]
        {
            prices.ConstructionId, prices.PerSquareMeterVnd, prices.PerCentimeterVnd,
            prices.PerDevelopedSquareMeterVnd, prices.LettersExcludePower ? Yes : No, tier?.FromMm, tier?.ToMm,
            tier?.PriceVnd,
        });
    }

    private static List<SignPrices> ReadSigns(IReadOnlyList<ExcelRow> rows)
    {
        var signs = ReadGroups(rows, "Mã kiểu chữ",
            row => new SignPrices
            {
                ConstructionId = row.Text("Mã kiểu chữ"),
                PerSquareMeterVnd = row.Money("Giá mỗi m² khung bao (đ)"),
                PerCentimeterVnd = row.Money("Giá mỗi cm cao (đ)"),
                PerDevelopedSquareMeterVnd = row.Money("Giá mỗi m² mặt và thành (đ)"),
                LettersExcludePower = row.YesNo("Giá chữ chưa gồm nguồn"),
            },
            ReadTier,
            (prices, tiers) => prices with { PerLetter = [.. tiers.OrderBy(tier => tier.FromMm)] });
        foreach (var prices in signs)
            CheckTiers(prices, rows);
        return signs;
    }

    private static LetterTier? ReadTier(ExcelRow row)
    {
        if (row.Measure("Chữ cao từ (mm)") is null && row.Measure("Chữ cao dưới (mm)") is null)
            return null;
        var tier = new LetterTier(row.RequiredMeasure("Chữ cao từ (mm)"), row.RequiredMeasure("Chữ cao dưới (mm)"),
            row.Money("Giá mỗi chữ (đ)"));
        if (tier.ToMm <= tier.FromMm)
            row.Report("Chữ cao dưới (mm)", "phải lớn hơn ô Chữ cao từ.");
        return tier;
    }

    private static void CheckTiers(SignPrices prices, IReadOnlyList<ExcelRow> rows)
    {
        for (var i = 1; i < prices.PerLetter.Count; i++)
        {
            var (before, tier) = (prices.PerLetter[i - 1], prices.PerLetter[i]);
            if (tier.FromMm >= before.ToMm)
                continue;
            var row = rows.Last(row => row.Text("Mã kiểu chữ", required: false) == prices.ConstructionId);
            row.Report("Chữ cao từ (mm)", $"hai bậc của {prices.ConstructionId} chồng nhau ở "
                + $"{PriceText.Number(tier.FromMm)} mm. Sửa để bậc sau bắt đầu từ chỗ bậc trước kết thúc.");
        }
    }

    private static LedModule ReadLed(ExcelRow row) => new()
    {
        Id = row.Text("Mã"),
        Name = row.Text("Tên"),
        LengthMm = row.RequiredMeasure("Dài (mm)", 1, 1000),
        WidthMm = row.RequiredMeasure("Rộng (mm)", 1, 1000),
        Watts = row.RequiredMeasure("Công suất (W)", 0.01, 100),
        MaxPerRun = (int)row.RequiredMeasure("Số module mỗi nhánh", 1, 1000),
        PriceVnd = row.Money("Giá (đ)"),
    };

    private static PowerSupply ReadSupply(ExcelRow row)
    {
        var supply = new PowerSupply
        {
            Id = row.Text("Mã"),
            Name = row.Text("Tên"),
            RatedWatts = row.RequiredMeasure("Công suất ghi trên vỏ (W)", 1, 10_000),
            UsableWatts = row.RequiredMeasure("Tải cho phép (W)", 1, 10_000),
            PriceVnd = row.Money("Giá (đ)"),
        };
        if (supply.UsableWatts > supply.RatedWatts)
            row.Report("Tải cho phép (W)", "không được lớn hơn công suất ghi trên vỏ.");
        return supply;
    }

    private static WorkRate ReadWork(ExcelRow row) => new(row.Text("Mã"), row.Text("Tên"),
        row.Choice("Tính theo", Units, PriceText.Name), row.Money("Chi phí (đ)"))
    {
        Constructions = row.Choices("Chỉ cho kiểu chữ (mã)", Constructions, id => id),
        Families = row.Choices("Chỉ cho vật liệu", Families, PriceText.Name),
    };

    private static List<CutRate> ReadCutRates(IReadOnlyList<ExcelRow> rows)
    {
        var rates = new List<CutRate>();
        foreach (var row in rows)
        {
            var rate = new CutRate
            {
                Family = row.Choice("Loại", Families, PriceText.Name),
                ThicknessMm = row.RequiredMeasure("Dày (mm)", 0.05, 500),
                PerMeterVnd = row.Money("Giá mỗi mét (đ)"),
                PerPierceVnd = row.Money("Giá mỗi lỗ (đ)"),
                MetersPerMinute = row.Measure("Tốc độ (m/phút)", 0, 1000) ?? 0,
                PierceSeconds = row.Measure("Thời gian mồi (giây)", 0, 600) ?? 0,
            };
            if (rates.Any(other => other.Family == rate.Family && other.ThicknessMm == rate.ThicknessMm))
                row.Report("Dày (mm)", $"{PriceText.Name(rate.Family)} dày này đã có ở dòng trên. Xoá bớt một dòng.");
            rates.Add(rate);
        }
        return rates;
    }

    private static List<T> ReadSingles<T>(IReadOnlyList<ExcelRow> rows, Func<ExcelRow, T> read)
    {
        var byId = rows.GroupBy(row => row.Text("Mã", required: false));
        foreach (var repeated in byId.SelectMany(group => group.Skip(1)))
            repeated.Report("Mã", "mã này đã có ở dòng trên. Mỗi mã chỉ một dòng.");
        return rows.Select(read).ToList();
    }

    /// <summary>
    /// Rows with the same id describe one item: they repeat its own columns and each adds one entry,
    /// such as a sheet size.
    /// </summary>
    private static List<T> ReadGroups<T, TEntry>(IReadOnlyList<ExcelRow> rows, string idColumn,
        Func<ExcelRow, T> readItem, Func<ExcelRow, TEntry?> readEntry, Func<T, List<TEntry>, T> combine)
        where T : class
        where TEntry : class
    {
        var items = new List<T>();
        foreach (var group in rows.GroupBy(row => row.Text(idColumn, required: false)))
        {
            var first = readItem(group.First());
            foreach (var row in group.Skip(1))
            {
                if (!readItem(row).Equals(first))
                {
                    row.Report(idColumn, $"các cột chung của mã {group.Key} khác dòng {group.First().Number}. "
                        + "Ghi giống nhau ở mọi dòng cùng mã.");
                }
            }
            items.Add(combine(first, group.Select(readEntry).OfType<TEntry>().ToList()));
        }
        return items;
    }

    private static void CheckReturnSheets(PriceBook book, List<ImportProblem> problems)
    {
        foreach (var sides in book.Returns)
        {
            if (sides.SheetMaterialId is { } id && book.Material(id) is null)
            {
                problems.Add(new ImportProblem(Returns.Name, 0, "",
                    $"{sides.Id} cắt từ tấm {id}, nhưng trang Tấm không có mã đó."));
            }
        }
    }

    /// <summary>One value of the price book that has a line of its own.</summary>
    private sealed record GeneralItem(string Name, Func<PriceBook, object?> Get,
        Func<PriceBook, ExcelRow, string, PriceBook> Set)
    {
        public static GeneralItem Money(string name, Func<PriceBook, long> get, Func<PriceBook, long, PriceBook> set) =>
            new(name, book => get(book), (book, row, column) => set(book, row.Money(column)));

        public static GeneralItem Measure(string name, double least, double most, Func<PriceBook, double> get,
            Func<PriceBook, double, PriceBook> set) =>
            new(name, book => get(book), (book, row, column) => set(book, row.RequiredMeasure(column, least, most)));
    }
}
