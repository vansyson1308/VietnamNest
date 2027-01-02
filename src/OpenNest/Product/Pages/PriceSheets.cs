#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages;

internal enum PriceTab
{
    Sheets,
    Returns,
    Lighting,
    Work,
    Signs,
    Cutting,
    General,
}

/// <summary>
/// Turns the price book into tables to edit in place. A cell changes the book it is given, by position, so
/// tables must be made again after each change.
/// </summary>
internal static class PriceSheets
{
    public static IReadOnlyList<(PriceTab Tab, string Name)> Tabs { get; } =
    [
        (PriceTab.Sheets, "Tấm"), (PriceTab.Returns, "Thành chữ"), (PriceTab.Lighting, "LED và nguồn"),
        (PriceTab.Work, "Công thợ"), (PriceTab.Signs, "Giá bán biển"), (PriceTab.Cutting, "Giá cắt laser"),
        (PriceTab.General, "Chung"),
    ];

    public static PriceSheet Of(PriceTab tab, PriceBook book, CustomerKind customer = CustomerKind.Retail) =>
        book.IsSample ? SampleMarks.On(tab, Make(tab, book, customer), customer) : Make(tab, book, customer);

    internal static PriceSheet Make(PriceTab tab, PriceBook book, CustomerKind customer) => tab switch
    {
        PriceTab.Sheets => Sheets(book),
        PriceTab.Returns => Returns(book),
        PriceTab.Lighting => Lighting(book),
        PriceTab.Work => Work(book),
        PriceTab.Signs => Signs(book, customer),
        PriceTab.Cutting => Cutting(book),
        _ => General(book),
    };

    private static PriceSheet Sheets(PriceBook book) => new(
        [
            new("Tên tấm", 180, 10, false), new("Dày", 58), new("Rộng", 66), new("Dài", 66),
            new("Giá một tấm", 108), new("Giá mỗi kg", 98), new("Thành tiền tấm", 124),
        ],
        book.Materials.SelectMany((material, at) => material.Sizes.Select((size, sizeAt) =>
            SheetLine(material, at, size, sizeAt))).ToList())
    {
        Hint = "Cỡ tính bằng mm. Kim loại mua theo cân thì để trống Giá một tấm và điền Giá mỗi kg.",
        Additions = [.. book.Materials.Select((material, at) =>
            new PriceAddition($"Khổ khác của {material.Name}",
                current => AddSize(current, at)) { ForLine = $"{material.Id}/" })],
    };

    private static PriceLine SheetLine(SheetMaterial material, int at, SheetSize size, int sizeAt)
    {
        return new PriceLine($"{material.Id}/{sizeAt}",
        [
            new TextCell(material.Name, (book, name) => Change(book, item => item with { Name = name })),
            new NumberCell(material.ThicknessMm, 0.1, 100,
                (book, value) => Change(book, item => item with { ThicknessMm = value!.Value })),
            new NumberCell(size.WidthMm, 50, 10_000,
                (book, value) => ChangeSize(book, old => old with { WidthMm = value!.Value })),
            new NumberCell(size.LengthMm, 50, 20_000,
                (book, value) => ChangeSize(book, old => old with { LengthMm = value!.Value })),
            new MoneyCell(size.PriceVnd, (book, value) => ChangeSize(book, old => old with { PriceVnd = value })),
            new MoneyCell(material.PricePerKgVnd,
                (book, value) => Change(book, item => item with { PricePerKgVnd = value })),
            new FixedCell(material.PriceOf(size) is > 0 and var price ? MoneyText.Format(price) : "chưa có giá"),
        ])
        {
            Remove = book => material.Sizes.Count > 1
                ? Change(book, item => item with { Sizes = Without(item.Sizes, sizeAt) })
                : book with { Materials = Without(book.Materials, at) },
        };

        PriceBook Change(PriceBook book, Func<SheetMaterial, SheetMaterial> change) =>
            book with { Materials = With(book.Materials, at, change) };

        PriceBook ChangeSize(PriceBook book, Func<SheetSize, SheetSize> change) =>
            Change(book, item => item with { Sizes = With(item.Sizes, sizeAt, change) });
    }

    private static (PriceBook Book, string LineId) AddSize(PriceBook book, int at)
    {
        var material = book.Materials[at];
        var last = material.Sizes.Count > 0 ? material.Sizes[^1] : new SheetSize(1220, 2440, 0);
        var changed = With(book.Materials, at,
            item => item with { Sizes = [.. item.Sizes, last with { PriceVnd = 0 }] });
        return (book with { Materials = changed }, $"{material.Id}/{material.Sizes.Count}");
    }

    /// <summary>A material the shop typed in, with one size.</summary>
    public static (PriceBook Book, string LineId) AddMaterial(PriceBook book, string name, MaterialFamily family,
        double thicknessMm, SheetSize size, long pricePerKg)
    {
        var like = book.Materials.FirstOrDefault(material => material.Family == family);
        var added = new SheetMaterial
        {
            Id = FreeId("tam", book.Materials.Select(material => material.Id)),
            Name = name,
            Family = family,
            ThicknessMm = thicknessMm,
            Density = like?.Density ?? 1,
            PartsMayTurn = like?.PartsMayTurn ?? true,
            PricePerKgVnd = pricePerKg,
            Sizes = [size],
        };
        return (book with { Materials = [.. book.Materials, added] }, $"{added.Id}/0");
    }

    private static PriceSheet Returns(PriceBook book) => new(
        [new("Thành chữ", 230, 10, false), new("Cao (mm)", 90), new("Giá mỗi mét", 120),
            new("Cách tính", 200, 6, false)],
        book.Returns.SelectMany((item, at) => ReturnLines(book, item, at)).ToList())
    {
        Hint = "Giá dải thành mua theo mét. Thành cắt từ tấm thì app tự tính theo giá tấm.",
        Additions = [.. book.Returns.Select((item, at) => (item, at)).Where(pair => pair.item.SheetMaterialId is null)
            .Select(pair => new PriceAddition(pair.item.Name, current => AddHeight(current, pair.at)))],
    };

    private static IEnumerable<PriceLine> ReturnLines(PriceBook book, ReturnMaterial item, int at)
    {
        if (item.SheetMaterialId is { } sheet)
        {
            var name = book.Material(sheet)?.Name ?? sheet;
            return [new PriceLine(item.Id,
                [new FixedCell(item.Name), PriceCell.Blank, PriceCell.Blank, new FixedCell($"Theo giá {name}")])];
        }
        return item.Heights.Select((height, heightAt) => new PriceLine($"{item.Id}/{heightAt}",
        [
            new FixedCell(item.Name),
            new NumberCell(height.HeightMm, 5, 1000,
                (current, value) => Change(current, heightAt, old => old with { HeightMm = value!.Value })),
            new MoneyCell(height.PricePerMeterVnd,
                (current, value) => Change(current, heightAt, old => old with { PricePerMeterVnd = value })),
            new FixedCell("Theo mét"),
        ])
        {
            Remove = item.Heights.Count < 2 ? null : current => current with
            {
                Returns = With(current.Returns, at, old => old with { Heights = Without(old.Heights, heightAt) }),
            },
        });

        PriceBook Change(PriceBook current, int heightAt, Func<ReturnHeight, ReturnHeight> change) => current with
        {
            Returns = With(current.Returns, at, old => old with { Heights = With(old.Heights, heightAt, change) }),
        };
    }

    private static (PriceBook Book, string LineId) AddHeight(PriceBook book, int at)
    {
        var item = book.Returns[at];
        var tallest = item.Heights.Count == 0 ? 40 : item.Heights.Max(height => height.HeightMm);
        var changed = With(book.Returns, at,
            old => old with { Heights = [.. old.Heights, new ReturnHeight(tallest + 20, 0)] });
        return (book with { Returns = changed }, $"{item.Id}/{item.Heights.Count}");
    }

    private static PriceSheet Lighting(PriceBook book) => new(
        [
            new("Tên", 180, 10, false), new("Dài", 56), new("Rộng", 62), new("Công suất (W)", 122),
            new("Tải (W)", 78), new("LED mỗi nhánh", 124), new("Giá một cái", 104),
        ],
        [.. book.LedModules.Select((led, at) => LedLine(led, at)),
            .. book.PowerSupplies.Select((supply, at) => SupplyLine(supply, at))])
    {
        Hint = "Tải là mức xưởng cho nguồn chạy lâu dài, thường 80% công suất ghi trên vỏ. Cỡ tính bằng mm.",
        Additions = [new("Module LED", AddLed), new("Bộ nguồn", AddSupply)],
    };

    private static PriceLine LedLine(LedModule led, int at)
    {
        return new PriceLine(led.Id,
        [
            new TextCell(led.Name, (book, name) => Change(book, item => item with { Name = name })),
            new NumberCell(led.LengthMm, 5, 500,
                (book, value) => Change(book, item => item with { LengthMm = value!.Value })),
            new NumberCell(led.WidthMm, 3, 200,
                (book, value) => Change(book, item => item with { WidthMm = value!.Value })),
            new NumberCell(led.Watts, 0.05, 100,
                (book, value) => Change(book, item => item with { Watts = value!.Value })),
            PriceCell.Blank,
            new NumberCell(led.MaxPerRun, 1, 1000,
                (book, value) => Change(book, item => item with { MaxPerRun = (int)value!.Value })) { Decimals = 0 },
            new MoneyCell(led.PriceVnd, (book, value) => Change(book, item => item with { PriceVnd = value })),
        ])
        {
            Remove = book => book with { LedModules = Without(book.LedModules, at) },
        };

        PriceBook Change(PriceBook book, Func<LedModule, LedModule> change) =>
            book with { LedModules = With(book.LedModules, at, change) };
    }

    private static PriceLine SupplyLine(PowerSupply supply, int at)
    {
        return new PriceLine(supply.Id,
        [
            new TextCell(supply.Name, (book, name) => Change(book, item => item with { Name = name })),
            PriceCell.Blank, PriceCell.Blank,
            new NumberCell(supply.RatedWatts, 1, 10_000, (book, value) => Change(book, item => item with
            {
                RatedWatts = value!.Value,
                UsableWatts = System.Math.Min(item.UsableWatts, value.Value),
            })),
            new NumberCell(supply.UsableWatts, 1, supply.RatedWatts,
                (book, value) => Change(book, item => item with { UsableWatts = value!.Value })),
            PriceCell.Blank,
            new MoneyCell(supply.PriceVnd, (book, value) => Change(book, item => item with { PriceVnd = value })),
        ])
        {
            Remove = book => book with { PowerSupplies = Without(book.PowerSupplies, at) },
        };

        PriceBook Change(PriceBook book, Func<PowerSupply, PowerSupply> change) =>
            book with { PowerSupplies = With(book.PowerSupplies, at, change) };
    }

    private static (PriceBook Book, string LineId) AddLed(PriceBook book)
    {
        var id = FreeId("led", book.LedModules.Select(led => led.Id));
        var led = new LedModule
        {
            Id = id,
            Name = "Module LED mới",
            LengthMm = 75,
            WidthMm = 12,
            Watts = 0.72,
            MaxPerRun = 20
        };
        return (book with { LedModules = [.. book.LedModules, led] }, id);
    }

    private static (PriceBook Book, string LineId) AddSupply(PriceBook book)
    {
        var id = FreeId("nguon", book.PowerSupplies.Select(supply => supply.Id));
        var supply = new PowerSupply { Id = id, Name = "Bộ nguồn mới", RatedWatts = 100, UsableWatts = 80 };
        return (book with { PowerSupplies = [.. book.PowerSupplies, supply] }, id);
    }

    private static PriceSheet Work(PriceBook book) => new(
        [new("Việc", 280, 10, false), new("Tính theo", 160, 0, false), new("Xưởng tốn", 160)],
        book.Work.Select((rate, at) => new PriceLine(rate.Id,
        [
            new FixedCell(rate.Name), new FixedCell($"mỗi {PriceText.Name(rate.Unit)}"),
            new MoneyCell(rate.CostVnd, (current, value) => current with
            {
                Work = With(current.Work, at, old => old with { CostVnd = value }),
            }),
        ])).ToList())
    {
        Hint = "Mỗi việc tốn bao nhiêu, để tính giá vốn. Chi phí chung cộng thêm trên các số này. Khách không thấy.",
    };

    private static PriceSheet Signs(PriceBook book, CustomerKind customer)
    {
        var prices = ListOf(book, customer);
        var names = SignConstructions.Defaults().ToDictionary(kind => kind.Id, kind => kind.Name);
        return new PriceSheet(
            [
                new("Kiểu chữ", 216, 10, false), new("Mỗi m²", 84), new("Mỗi cm cao", 98),
                new("m² mặt + thành", 128), new("Cao từ", 66), new("đến", 56), new("Một chữ", 80),
            ],
            prices.SelectMany((item, at) =>
                SignLines(item, at, names.GetValueOrDefault(item.ConstructionId, item.ConstructionId),
                customer)).ToList())
        {
            Hint = "Cách nào xưởng không bán thì để trống. Chữ cao tính bằng mm, từ số đầu đến dưới số sau.",
            Additions = [.. prices.Select((item, at) => new PriceAddition(
                names.GetValueOrDefault(item.ConstructionId, item.ConstructionId),
                current => AddTier(current, customer, at)))],
        };
    }

    private static IEnumerable<PriceLine> SignLines(SignPrices item, int at, string name, CustomerKind customer)
    {
        yield return new PriceLine(item.ConstructionId,
        [
            new FixedCell(name),
            new MoneyCell(item.PerSquareMeterVnd,
                (book, value) => Change(book, old => old with { PerSquareMeterVnd = value })),
            new MoneyCell(item.PerCentimeterVnd,
                (book, value) => Change(book, old => old with { PerCentimeterVnd = value })),
            new MoneyCell(item.PerDevelopedSquareMeterVnd,
                (book, value) => Change(book, old => old with { PerDevelopedSquareMeterVnd = value })),
            PriceCell.Blank, PriceCell.Blank, PriceCell.Blank,
        ])
        { IsHeading = true };
        for (var i = 0; i < item.PerLetter.Count; i++)
        {
            var (tier, tierAt) = (item.PerLetter[i], i);
            yield return new PriceLine($"{item.ConstructionId}/{i}",
            [
                new FixedCell("      theo chữ"), PriceCell.Blank, PriceCell.Blank, PriceCell.Blank,
                new NumberCell(tier.FromMm, 0, tier.ToMm,
                    (book, value) => ChangeTier(book, tierAt, old => old with { FromMm = value!.Value })),
                new NumberCell(tier.ToMm, tier.FromMm, 10_000,
                    (book, value) => ChangeTier(book, tierAt, old => old with { ToMm = value!.Value })),
                new MoneyCell(tier.PriceVnd,
                    (book, value) => ChangeTier(book, tierAt, old => old with { PriceVnd = value })),
            ])
            {
                Remove = book => Change(book, old => old with { PerLetter = Without(old.PerLetter, tierAt) }),
            };
        }

        PriceBook Change(PriceBook book, Func<SignPrices, SignPrices> change) =>
            WithList(book, customer, With(ListOf(book, customer), at, change));

        PriceBook ChangeTier(PriceBook book, int tierAt, Func<LetterTier, LetterTier> change) =>
            Change(book, old => old with { PerLetter = With(old.PerLetter, tierAt, change) });
    }

    private static (PriceBook Book, string LineId) AddTier(PriceBook book, CustomerKind customer, int at)
    {
        var item = ListOf(book, customer)[at];
        var from = item.PerLetter.Count == 0 ? 100 : item.PerLetter.Max(tier => tier.ToMm);
        var changed = With(ListOf(book, customer), at,
            old => old with { PerLetter = [.. old.PerLetter, new LetterTier(from, from + 200, 0)] });
        return (WithList(book, customer, changed), $"{item.ConstructionId}/{item.PerLetter.Count}");
    }

    private static IReadOnlyList<SignPrices> ListOf(PriceBook book, CustomerKind customer) =>
        customer == CustomerKind.Trade ? book.TradeSigns : book.RetailSigns;

    private static PriceBook WithList(PriceBook book, CustomerKind customer, IReadOnlyList<SignPrices> list) =>
        customer == CustomerKind.Trade ? book with { TradeSigns = list } : book with { RetailSigns = list };

    private static PriceSheet Cutting(PriceBook book) => new(
        [
            new("Vật liệu", 120, 10, false), new("Dày (mm)", 88), new("Giá mỗi mét", 110), new("Giá mỗi lỗ", 98),
            new("Tốc độ (m/phút)", 134), new("Mồi lỗ (giây)", 112),
        ],
        book.CutRates.Select((rate, at) => (rate, at)).OrderBy(pair => pair.rate.Family)
            .ThenBy(pair => pair.rate.ThicknessMm).Select(pair => RateLine(pair.rate, pair.at)).ToList())
    {
        Hint = "Độ dày nằm giữa hai dòng thì app tính giá ở giữa. Tốc độ chỉ để ước giờ máy, để trống nếu chưa biết.",
        Additions = [.. Enum.GetValues<MaterialFamily>().Select(family =>
            new PriceAddition(PriceText.Name(family), current => AddRate(current, family)))],
    };

    private static PriceLine RateLine(CutRate rate, int at)
    {
        return new PriceLine($"{at}",
        [
            new FixedCell(PriceText.Name(rate.Family)),
            new NumberCell(rate.ThicknessMm, 0.1, 100,
                (book, value) => Change(book, old => old with { ThicknessMm = value!.Value })),
            new MoneyCell(rate.PerMeterVnd, (book, value) => Change(book, old => old with { PerMeterVnd = value })),
            new MoneyCell(rate.PerPierceVnd, (book, value) => Change(book, old => old with { PerPierceVnd = value })),
            new NumberCell(rate.MetersPerMinute, 0, 500,
                (book, value) => Change(book, old => old with { MetersPerMinute = value ?? 0 })) { ZeroIsBlank = true },
            new NumberCell(rate.PierceSeconds, 0, 600,
                (book, value) => Change(book, old => old with { PierceSeconds = value ?? 0 })) { ZeroIsBlank = true },
        ])
        {
            Remove = book => book with { CutRates = Without(book.CutRates, at) },
        };

        PriceBook Change(PriceBook book, Func<CutRate, CutRate> change) =>
            book with { CutRates = With(book.CutRates, at, change) };
    }

    private static (PriceBook Book, string LineId) AddRate(PriceBook book, MaterialFamily family)
    {
        var thickest = book.CutRates.Where(rate => rate.Family == family).Select(rate => rate.ThicknessMm)
            .DefaultIfEmpty(0).Max();
        var rate = new CutRate { Family = family, ThicknessMm = thickest + 1 };
        return (book with { CutRates = [.. book.CutRates, rate] }, $"{book.CutRates.Count}");
    }

    private static PriceSheet General(PriceBook book) => new(
        [new("Mục", 300, 12, false), new("Giá trị", 130), new("", 220, 8, false)],
        [
            Money("Một đơn ít nhất", book.MinimumJobVnd, "đ, đơn nhỏ hơn vẫn tính bằng này",
                (current, value) => current with { MinimumJobVnd = value }),
            Percent("Lấy gấp, cộng thêm", book.RushPercent, "% tiền cắt", 0, 500,
                (current, value) => current with { RushPercent = value }),
            Percent("Hao hụt tấm", book.WastePercent, "% diện tích chi tiết", 0, 500,
                (current, value) => current with { WastePercent = value }),
            Percent("Cộng vào giá tấm khi bán kèm cắt", book.MaterialMarkupPercent, "% giá tấm", 0, 500,
                (current, value) => current with { MaterialMarkupPercent = value }),
            Percent("Chi phí chung: thuê xưởng, điện, hao máy", book.OverheadPercent, "% tiền công và giờ máy", 0, 500,
                (current, value) => current with { OverheadPercent = value }),
            Percent("Lãi mong muốn", book.TargetMarginPercent, "% giá bán", 0, 95,
                (current, value) => current with { TargetMarginPercent = value }),
            Percent("Hệ số giờ máy", book.MachineTimeFactor, "lần thời gian cắt thuần", 1, 20,
                (current, value) => current with { MachineTimeFactor = value }),
            Money("Làm tròn giá biển đến", book.RoundToVnd, "đ",
                (current, value) => current with { RoundToVnd = System.Math.Max(1, value) }),
            Money("Nền biển có khung, bán khách lẻ", book.RetailPanelPerSquareMeterVnd, "đ mỗi m²",
                (current, value) => current with { RetailPanelPerSquareMeterVnd = value }),
            Money("Nền biển có khung, bán thợ", book.TradePanelPerSquareMeterVnd, "đ mỗi m²",
                (current, value) => current with { TradePanelPerSquareMeterVnd = value }),
            new PriceLine("Thuế GTGT",
            [
                new FixedCell("Thuế GTGT"),
                new NumberCell(book.VatPercent, 0, 10, (current, value) => current with { VatPercent = (int?)value })
                    { MayBeEmpty = true, Decimals = 0 },
                new FixedCell("%, để trống là không tách thuế"),
            ]),
            .. book.Discounts.Select((tier, at) => DiscountLine(tier, at)),
        ])
    {
        Hint = "Các mức dùng cho mọi đơn.",
        Additions = [new("Mức chiết khấu", AddDiscount)],
    };

    private static PriceLine Money(string name, long value, string unit, Func<PriceBook, long, PriceBook> set) =>
        new(name, [new FixedCell(name), new MoneyCell(value, set), new FixedCell(unit)]);

    private static PriceLine Percent(string name, double value, string unit, double least, double most,
        Func<PriceBook, double, PriceBook> set) => new(name,
        [new FixedCell(name), new NumberCell(value, least, most, (book, typed) => set(book, typed!.Value)),
            new FixedCell(unit)]);

    /// <summary>Two values in one row: the amount under "Giá trị", the percentage in the last column.</summary>
    private static PriceLine DiscountLine(DiscountTier tier, int at) => new($"giam/{at}",
    [
        new FixedCell($"Giảm {NumberText.Format(tier.Percent, 2)}% tiền cắt khi tiền cắt từ"),
        new MoneyCell(tier.FromVnd, (book, value) => ChangeDiscount(book, at, old => old with { FromVnd = value })),
        new NumberCell(tier.Percent, 0, 90,
            (book, value) => ChangeDiscount(book, at, old => old with { Percent = value!.Value })),
    ])
    {
        Remove = book => book with { Discounts = Without(book.Discounts, at) },
    };

    private static PriceBook ChangeDiscount(PriceBook book, int at, Func<DiscountTier, DiscountTier> change) =>
        book with { Discounts = With(book.Discounts, at, change) };

    private static (PriceBook Book, string LineId) AddDiscount(PriceBook book)
    {
        var last = book.Discounts.OrderBy(tier => tier.FromVnd).LastOrDefault() ?? new DiscountTier(0, 0);
        return (book with { Discounts = [.. book.Discounts, new(last.FromVnd + 1_000_000, last.Percent)] },
            $"giam/{book.Discounts.Count}");
    }

    private static IReadOnlyList<T> With<T>(IReadOnlyList<T> list, int at, Func<T, T> change) =>
        list.Select((item, i) => i == at ? change(item) : item).ToList();

    private static IReadOnlyList<T> Without<T>(IReadOnlyList<T> list, int at) =>
        list.Where((_, i) => i != at).ToList();

    private static string FreeId(string stem, IEnumerable<string> taken)
    {
        var ids = taken.ToHashSet(StringComparer.Ordinal);
        return Enumerable.Range(1, int.MaxValue).Select(number => $"{stem}-rieng-{number}")
            .First(id => !ids.Contains(id));
    }
}
