using System.Globalization;

namespace VietnamNest.Shop.Pricing;

/// <summary>
/// Prices that fill the screens before the shop enters its own. "Research 1" and "3" below are the
/// market studies of sign shops and laser shops (January 2027); figures marked "assumed" have no
/// published source and are listed in <see cref="SampleGuesses"/>. Every price is before tax.
/// </summary>
public static class SamplePrices
{
    private const double AcrylicDensity = 1.19;
    private const double SteelDensity = 7.85;
    private const double Stainless304Density = 7.93;

    private static readonly (double Width, double Length)[] ThinMetalSizes =
        [(1250, 2500), (1000, 2000), (1500, 3000)];

    private static readonly (double Width, double Length)[] StainlessSizes =
        [(1220, 2440), (1000, 2000), (1500, 3000)];

    private static readonly (double Width, double Length)[] HotRolledSizes =
        [(1250, 2500), (1500, 3000), (1500, 6000), (2000, 6000)];

    public static PriceBook Create() => new()
    {
        IsSample = true,
        UpdatedOn = new DateOnly(2027, 1, 2),
        Materials =
        [
            .. Acrylic(), .. MirrorAcrylic(), .. Formex(), .. AluComposite(), .. SignStainless(),
            .. MirrorStainless(), .. Galvanized(), .. Steel(), .. Stainless304(), .. Stainless201(),
            .. Aluminium(), .. Fiberboard(),
        ],
        Returns = Returns(),
        LedModules = LedModules(),
        PowerSupplies = PowerSupplies(),
        Work = Work(),
        RetailSigns = RetailSigns(),
        TradeSigns = [.. RetailSigns().Select(prices => ToTrade(prices))],
        // Research 1, 2.2: an alu panel with its 25 x 25 frame.
        RetailPanelPerSquareMeterVnd = 600_000,
        TradePanelPerSquareMeterVnd = ToTrade(600_000, 1000),
        CutRates =
        [
            .. SteelCutting(), .. StainlessCutting(), .. AluminiumCutting(), .. AcrylicCutting(),
            .. WoodCutting(), .. PanelCutting(),
        ],
        // Research 3, 1.2: tiers one acrylic shop publishes.
        Discounts = [new(500_000, 5), new(1_000_000, 7.5), new(1_500_000, 10), new(2_500_000, 12.5)],
        // Assumed: between the 10,000 and 500,000 two shops publish (research 1, 2.3).
        MinimumJobVnd = 200_000,
        // Research 3, 1.2: 10 to 30 percent.
        RushPercent = 20,
        // Assumed; no shop publishes its waste, markup, overhead or margin. Overhead is on labor and machine
        // time: rent, power, tools and phone of 20 to 25 million a month over wages of 60 to 70 million.
        WastePercent = 15,
        MaterialMarkupPercent = 10,
        OverheadPercent = 30,
        TargetMarginPercent = 30,
        // Research 3, 6.1: back to 10 percent from January 1, 2027.
        VatPercent = 10,
    };

    // Research 1, 3.1: Taiwan acrylic, Son Bang price list of January 2026; milky and colored cost
    // 40,000 and 80,000 more than clear at every thickness.
    private static IEnumerable<SheetMaterial> Acrylic()
    {
        (double Thickness, long Clear)[] list =
        [
            (1.8, 560_000), (2, 593_000), (2.8, 795_000), (3, 852_000), (4, 1_136_000), (5, 1_421_000),
            (8, 2_364_000), (10, 2_955_000), (15, 4_432_000), (20, 5_910_000),
        ];
        foreach (var (thickness, clear) in list)
        {
            yield return Sheet("mica-sua", "Mica trắng sữa", "trắng sữa", thickness, clear + 40_000);
            yield return Sheet("mica-trong", "Mica trong", "trong", thickness, clear);
            yield return Sheet("mica-mau", "Mica màu", "màu", thickness, clear + 80_000);
        }

        static SheetMaterial Sheet(string id, string name, string color, double thickness, long price) => new()
        {
            Id = $"{id}-{Plain(thickness)}",
            Name = $"{name} {Plain(thickness)} mm",
            Family = MaterialFamily.Acrylic,
            ThicknessMm = thickness,
            Color = color,
            Density = AcrylicDensity,
            Sizes = [new(1220, 2440, price)],
        };
    }

    // Research 1, 3.1: mirror acrylic comes in 1220 x 1830.
    private static IEnumerable<SheetMaterial> MirrorAcrylic()
    {
        yield return Sheet("mica-guong-trang-1.9", "Mica gương trắng 1.9 mm", "gương trắng", 1_800_000);
        yield return Sheet("mica-guong-vang-1.9", "Mica gương vàng 1.9 mm", "gương vàng", 2_000_000);

        static SheetMaterial Sheet(string id, string name, string color, long price) => new()
        {
            Id = id,
            Name = name,
            Family = MaterialFamily.AcrylicMirror,
            ThicknessMm = 1.9,
            Color = color,
            Density = AcrylicDensity,
            Sizes = [new(1220, 1830, price)],
        };
    }

    // Research 1, 3.1: the newer of two lists (April 2026); the other is 20 to 50 percent higher.
    private static IEnumerable<SheetMaterial> Formex()
    {
        (double Thickness, long Price)[] list =
            [(2, 80_000), (3, 110_000), (5, 135_000), (8, 230_000), (10, 280_000)];
        return list.Select(item => new SheetMaterial
        {
            Id = $"formex-{Plain(item.Thickness)}",
            Name = $"Formex {Plain(item.Thickness)} mm",
            Family = MaterialFamily.Formex,
            ThicknessMm = item.Thickness,
            Color = "trắng",
            Density = 0.5,
            Sizes = [new(1220, 2440, item.Price)],
        });
    }

    // Research 1, 3.1: Alcorest list of April 2026, whose 10 percent tax is taken off here. Outdoor is PVDF
    // with 0.21 mm skins, indoor is PET with 0.10 mm skins. The indoor 4 mm price is assumed.
    private static IEnumerable<SheetMaterial> AluComposite()
    {
        yield return Sheet("alu-3", "Alu ngoài trời 3 mm", 3, 1.2,
            [new(1220, 2440, 864_000), new(1500, 3000, 1_305_000)]);
        yield return Sheet("alu-4", "Alu ngoài trời 4 mm", 4, 1.2,
            [new(1220, 2440, 955_000), new(1500, 3000, 1_443_000)]);
        yield return Sheet("alu-trong-nha-3", "Alu trong nhà 3 mm", 3, 1.1, [new(1220, 2440, 427_000)]);
        yield return Sheet("alu-trong-nha-4", "Alu trong nhà 4 mm", 4, 1.1, [new(1220, 2440, 518_000)]);

        static SheetMaterial Sheet(string id, string name, double thickness, double density,
            SheetSize[] sizes) => new()
            {
                Id = id,
                Name = name,
                Family = MaterialFamily.AluComposite,
                ThicknessMm = thickness,
                Density = density,
                Sizes = sizes,
            };
    }

    // Research 1, 3.1 gives 0.5 and 0.8 mm by the sheet; the others go by weight at the 304 price of
    // research 3, 2.
    private static IEnumerable<SheetMaterial> SignStainless()
    {
        (double Thickness, long Price)[] list = [(0.5, 790_000), (0.6, 0), (0.8, 1_280_000), (1, 0)];
        return list.Select(item => new SheetMaterial
        {
            Id = $"inox-304-{Thin(item.Thickness)}",
            Name = $"Inox 304 xước {Thin(item.Thickness)} mm",
            Family = MaterialFamily.Stainless,
            ThicknessMm = item.Thickness,
            Color = "xước",
            Density = Stainless304Density,
            PricePerKgVnd = 70_000,
            Sizes = [new(1220, 2440, item.Price), new(1000, 2000, 0)],
            PartsMayTurn = false,
        });
    }

    // Research 1, 3.1: 0.5 mm and 1.0 mm come from two lists that disagree in between, so 0.6 and
    // 0.8 mm are on the line joining them.
    private static IEnumerable<SheetMaterial> MirrorStainless()
    {
        (double Thickness, long Price)[] list =
            [(0.5, 1_850_000), (0.6, 1_930_000), (0.8, 2_090_000), (1, 2_250_000)];
        foreach (var (thickness, price) in list)
        {
            yield return Sheet("vang", "vàng", thickness, price);
            yield return Sheet("trang", "trắng", thickness, price);
        }

        static SheetMaterial Sheet(string id, string color, double thickness, long price) => new()
        {
            Id = $"inox-{id}-guong-{Thin(thickness)}",
            Name = $"Inox gương {color} {Thin(thickness)} mm",
            Family = MaterialFamily.StainlessMirror,
            ThicknessMm = thickness,
            Color = $"gương {color}",
            Density = Stainless304Density,
            Sizes = [new(1220, 2440, price)],
        };
    }

    // Research 1, 3.1 by the sheet; 1.5 mm and the larger sheet by weight from research 3, 2.
    private static IEnumerable<SheetMaterial> Galvanized()
    {
        (double Thickness, long Price)[] list = [(1, 539_000), (1.2, 674_000), (1.5, 0)];
        return list.Select(item => new SheetMaterial
        {
            Id = $"ton-{Thin(item.Thickness)}",
            Name = $"Tôn mạ kẽm {Thin(item.Thickness)} mm",
            Family = MaterialFamily.Galvanized,
            ThicknessMm = item.Thickness,
            Density = SteelDensity,
            PricePerKgVnd = 24_000,
            Sizes = [new(1200, 2400, item.Price), new(1250, 2500, 0)],
        });
    }

    // Research 3, 2: cold rolled SPCC 22,000 per kg, hot rolled SS400 13,500 to 17,000.
    private static IEnumerable<SheetMaterial> Steel()
    {
        foreach (var thickness in new[] { 1, 1.2, 1.5 })
        {
            yield return Metal("thep", "Thép SPCC", MaterialFamily.Steel, thickness, SteelDensity, 22_000,
                ThinMetalSizes);
        }
        foreach (var thickness in new double[] { 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 18, 20 })
        {
            yield return Metal("thep", "Thép SS400", MaterialFamily.Steel, thickness, SteelDensity, 15_000,
                HotRolledSizes);
        }
    }

    // Research 3, 2: cold rolled 2B 68,500 to 72,000 per kg, hot rolled No.1 52,300 to 58,100.
    private static IEnumerable<SheetMaterial> Stainless304()
    {
        foreach (var thickness in new[] { 0.5, 0.6, 0.8, 1, 1.2, 1.5, 2, 3 })
        {
            yield return Metal("inox-304-2b", "Inox 304 2B", MaterialFamily.Stainless, thickness, Stainless304Density,
                70_000, StainlessSizes);
        }
        foreach (var thickness in new double[] { 3, 4, 5, 6, 8, 10, 12 })
        {
            yield return Metal("inox-304-no1", "Inox 304 No.1", MaterialFamily.Stainless, thickness,
                Stainless304Density, 55_000, [(1500, 3000), (1500, 6000)]);
        }
    }

    // Research 3, 2: 45,000 per kg in the worked example, No.1 about 37,000.
    private static IEnumerable<SheetMaterial> Stainless201()
    {
        foreach (var thickness in new[] { 0.5, 0.6, 0.8, 1, 1.2, 1.5, 2 })
        {
            yield return Metal("inox-201", "Inox 201", MaterialFamily.Stainless, thickness, 7.8, 45_000,
                StainlessSizes);
        }
        foreach (var thickness in new double[] { 3, 4, 5, 6, 8, 10, 12 })
        {
            yield return Metal("inox-201", "Inox 201", MaterialFamily.Stainless, thickness, 7.8, 37_000,
                [(1500, 3000), (1500, 6000)]);
        }
    }

    // Research 3, 2: about 90,000 per kg.
    private static IEnumerable<SheetMaterial> Aluminium() =>
        new[] { 1, 1.5, 2, 3, 4, 5, 6, 8, 10 }.Select(thickness => Metal("nhom-5052", "Nhôm 5052",
            MaterialFamily.Aluminium, thickness, 2.68, 90_000, [(1250, 2500), (1500, 3000)]));

    // No sheet price was found, so quotes say the price is missing until the shop enters one.
    private static IEnumerable<SheetMaterial> Fiberboard() =>
        new double[] { 3, 5, 9, 12 }.Select(thickness => Metal("mdf", "MDF", MaterialFamily.Wood, thickness, 0.75, 0,
            [(1220, 2440)]));

    private static SheetMaterial Metal(string id, string name, MaterialFamily family, double thickness,
        double density, long perKg, (double Width, double Length)[] sizes) => new()
        {
            Id = $"{id}-{Plain(thickness)}",
            Name = $"{name} {Plain(thickness)} mm",
            Family = family,
            ThicknessMm = thickness,
            Density = density,
            PricePerKgVnd = perKg,
            Sizes = [.. sizes.Select(size => new SheetSize(size.Width, size.Length, 0))],
        };

    // Research 1, 3.2: the 50 mm coil costs 18,000 per meter; other heights are assumed in proportion.
    private static IReadOnlyList<ReturnMaterial> Returns() =>
    [
        new()
        {
            Id = "thanh-formex-5",
            Name = "Thành formex 5 mm cắt từ tấm",
            ThicknessMm = 5,
            SheetMaterialId = "formex-5",
        },
        new()
        {
            Id = "thanh-nhom-0.6",
            Name = "Thành nhôm cuộn 0.6 mm",
            ThicknessMm = 0.6,
            Heights = [new(40, 14_500), new(50, 18_000), new(60, 21_500), new(80, 29_000), new(100, 36_000)],
        },
        new()
        {
            Id = "thanh-inox-0.6",
            Name = "Thành inox 0.6 mm cắt từ tấm",
            ThicknessMm = 0.6,
            SheetMaterialId = "inox-304-0.6",
        },
        new()
        {
            Id = "thanh-ton-1.0",
            Name = "Thành tôn 1.0 mm cắt từ tấm",
            ThicknessMm = 1,
            SheetMaterialId = "ton-1.0",
        },
    ];

    // Research 1, 3.3. The 6113 price is the low end of the published 2,000 to 8,000.
    private static IReadOnlyList<LedModule> LedModules() =>
    [
        new()
        {
            Id = "led-7512-0.72",
            Name = "LED 7512 3 bóng 0.72 W",
            LengthMm = 75,
            WidthMm = 12,
            Watts = 0.72,
            MaxPerRun = 20,
            PriceVnd = 1_200,
        },
        new()
        {
            Id = "led-6113-1.2",
            Name = "LED 6113 3 bóng 1.2 W",
            LengthMm = 61,
            WidthMm = 13,
            Watts = 1.2,
            MaxPerRun = 20,
            PriceVnd = 2_000,
        },
    ];

    // Research 1, 2.4 and 3.3 price only the 33 A supply; the smaller ones are assumed.
    private static IReadOnlyList<PowerSupply> PowerSupplies() =>
    [
        Supply("nguon-12v5a", "Nguồn 12V 5A", 60, 90_000),
        Supply("nguon-12v10a", "Nguồn 12V 10A", 120, 140_000),
        Supply("nguon-12v20a", "Nguồn 12V 20A", 240, 220_000),
        Supply("nguon-12v33a", "Nguồn 12V 33A", 400, 350_000),
    ];

    private static PowerSupply Supply(string id, string name, double watts, long price) => new()
    {
        Id = id,
        Name = name,
        RatedWatts = watts,
        UsableWatts = watts * 0.8,
        PriceVnd = price,
    };

    private static readonly string[] FormexOrAluminumSides = ["mica-sang-formex", "mica-sang-nhom"];
    private static readonly string[] StainlessLetters = ["inox-mat-mica", "inox-hat-chan"];
    private static readonly string[] SteelLetters = ["ton-khong-den"];

    private static readonly MaterialFamily[] CutByFiber =
    [
        MaterialFamily.Steel, MaterialFamily.Stainless, MaterialFamily.StainlessMirror, MaterialFamily.Galvanized,
        MaterialFamily.Aluminium,
    ];

    // All assumed. An hour of work costs about 70,000: 12 million a month with insurance and bonus (wages of
    // 9 to 15 million, research 1, 1). A fiber laser costs 111,000 to 122,000 an hour to run (research 3, 3),
    // plus about 65,000 of wear on a 650 million machine and its operator. Shops must replace these first.
    private static IReadOnlyList<WorkRate> Work() =>
    [
        new("gio-may-kim-loai", "Giờ máy fiber cắt kim loại, gồm thợ", RateUnit.PerHour, 250_000)
            { Families = CutByFiber },
        new("gio-may", "Giờ máy CO2, CNC cắt mica, formex, alu, gỗ, gồm thợ", RateUnit.PerHour, 130_000)
        {
            Families = [.. Enum.GetValues<MaterialFamily>().Except(CutByFiber)],
        },
        new("nhan-file-cat", "Nhận file, lên tấm, nhặt và soạn hàng cắt", RateUnit.PerCuttingJob, 50_000),
        new("ra-file", "Ra file, chỉnh mẫu theo ý khách", RateUnit.PerDesign, 100_000),
        new("uon-thanh", "Uốn và dán thành formex, nhôm", RateUnit.PerMeterOfReturn, 15_000)
            { Constructions = FormexOrAluminumSides },
        new("han-inox", "Bẻ, hàn, mài thành inox", RateUnit.PerMeterOfReturn, 30_000)
            { Constructions = StainlessLetters },
        new("han-ton", "Bẻ, hàn, mài thành tôn", RateUnit.PerMeterOfReturn, 20_000) { Constructions = SteelLetters },
        new("son-ton", "Sơn chữ tôn, gồm sơn", RateUnit.PerMeterOfReturn, 8_000) { Constructions = SteelLetters },
        // About 3.5 kg of 25 x 25 steel tube a square meter at 20,000, and 40 minutes of welding and riveting.
        new("khung-nen", "Khung sắt hộp, ốp tấm nền", RateUnit.PerPanelSquareMeter, 120_000),
        new("keo", "Keo và vật tư phụ", RateUnit.PerMeterOfReturn, 1_500),
        new("rap-chu", "Ráp và làm sạch chữ", RateUnit.PerLetter, 15_000),
        new("gan-led", "Gắn LED, đi dây", RateUnit.PerLedModule, 700),
        new("hoan-thien", "Kiểm, thử sáng, đóng gói", RateUnit.PerSign, 60_000),
    ];

    // Research 1, 2.2. Letter prices are the middle of each published band, and a band reaches halfway
    // to the next one. Shops' prices per square meter and per centimeter differ up to threefold; where the
    // band is that wide, the value taken is the one nearest to what the same letters cost by the letter.
    private static IReadOnlyList<SignPrices> RetailSigns() =>
    [
        new()
        {
            ConstructionId = "mica-sang-formex",
            PerSquareMeterVnd = 2_200_000,
            PerCentimeterVnd = 12_000,
            PerLetter =
                [new(150, 225, 120_000), new(225, 375, 220_000), new(375, 550, 400_000), new(550, 850, 775_000)],
            LettersExcludePower = true,
        },
        new()
        {
            // 15 to 20 percent over the formex sides.
            ConstructionId = "mica-sang-nhom",
            PerSquareMeterVnd = 2_600_000,
            PerCentimeterVnd = 14_000,
            PerLetter =
                [new(150, 225, 141_000), new(225, 375, 259_000), new(375, 550, 470_000), new(550, 850, 911_000)],
            LettersExcludePower = true,
        },
        new()
        {
            ConstructionId = "inox-mat-mica",
            PerSquareMeterVnd = 3_800_000,
            PerCentimeterVnd = 18_000,
            PerLetter =
                [new(150, 225, 185_000), new(225, 375, 320_000), new(375, 550, 580_000), new(550, 850, 1_200_000)],
        },
        new() { ConstructionId = "inox-hat-chan", PerSquareMeterVnd = 3_500_000, PerCentimeterVnd = 18_000 },
        new()
        {
            ConstructionId = "ton-khong-den",
            PerSquareMeterVnd = 1_500_000,
            PerCentimeterVnd = 10_000,
            PerLetter =
                [new(200, 325, 120_000), new(325, 475, 230_000), new(475, 650, 520_000), new(650, 950, 950_000)],
        },
        new() { ConstructionId = "mica-formex", PerSquareMeterVnd = 950_000, PerCentimeterVnd = 6_000 },
        new() { ConstructionId = "alu-khoet", PerSquareMeterVnd = 1_300_000 },
        // The centimeter price is assumed.
        new() { ConstructionId = "cat-phang", PerSquareMeterVnd = 800_000, PerCentimeterVnd = 5_000 },
    ];

    // Research 1, 2.3: other shops pay 25 to 30 percent less.
    private static SignPrices ToTrade(SignPrices retail) => retail with
    {
        PerSquareMeterVnd = ToTrade(retail.PerSquareMeterVnd, 1000),
        PerCentimeterVnd = ToTrade(retail.PerCentimeterVnd, 100),
        PerLetter = [.. retail.PerLetter.Select(tier => tier with { PriceVnd = ToTrade(tier.PriceVnd, 1000) })],
    };

    private static long ToTrade(long retail, long step) =>
        (long)Math.Round(retail * 0.72 / step, MidpointRounding.AwayFromZero) * step;

    // Research 3, 1.3 and 1.4: medians of 3 to 10 shops. Speeds: research 3, 3, the 2.2 kW column and
    // 3.3 kW where 2.2 kW gives none. Pierce times are assumed.
    private static IEnumerable<CutRate> SteelCutting() => Rates(MaterialFamily.Steel,
    [
        (0.5, 4_500, 200, 13, 0.2), (1, 4_500, 300, 13, 0.2), (2, 4_500, 300, 6.5, 0.3), (3, 6_000, 500, 3.75, 0.5),
        (5, 10_000, 850, 2.5, 1), (6, 11_000, 900, 2, 1.5), (8, 13_000, 1_250, 1.5, 2), (10, 16_000, 1_450, 1.35, 3),
        (12, 19_000, 1_800, 0.85, 4), (16, 29_000, 3_000, 0.65, 7), (20, 41_000, 4_500, 0.5, 10),
    ]);

    // No published speed for 12 mm at this power, so its time stays unknown.
    private static IEnumerable<CutRate> StainlessCutting() => Rates(MaterialFamily.Stainless,
    [
        (0.5, 5_000, 350, 30, 0.2), (1, 7_000, 350, 30, 0.2), (2, 8_000, 750, 10.5, 0.3), (3, 10_000, 1_250, 5.5, 0.5),
        (5, 22_000, 2_500, 1.75, 1), (6, 25_000, 3_100, 1.35, 1.5), (8, 29_000, 3_300, 0.9, 2.5),
        (10, 41_000, 3_500, 0.7, 4), (12, 50_000, 3_600, 0, 0),
    ]);

    // No shop publishes pierce prices for aluminum; those of stainless are used.
    private static IEnumerable<CutRate> AluminiumCutting() => Rates(MaterialFamily.Aluminium,
    [
        (1, 8_000, 350, 21, 0.2), (2, 9_000, 750, 9.5, 0.3), (3, 9_000, 1_250, 4, 0.5), (5, 24_000, 2_500, 1.5, 1),
        (6, 29_500, 3_100, 0.7, 1.5), (8, 31_000, 3_300, 0, 0), (10, 31_000, 3_500, 0, 0),
    ]);

    // Research 3, 1.5. Speeds and pierce times are assumed for a CO2 laser of about 100 W.
    private static IEnumerable<CutRate> AcrylicCutting() => Rates(MaterialFamily.Acrylic,
    [
        (1.5, 5_000, 0, 1.5, 0.3), (2, 6_500, 0, 1.2, 0.3), (3, 10_000, 0, 0.9, 0.5), (5, 15_000, 0, 0.48, 1),
        (8, 21_500, 0, 0.24, 2), (10, 30_000, 0, 0.15, 3),
    ]);

    // Research 3, 1.5: 2,500 to 8,000 per meter for 3 to 18 mm. Speeds are assumed.
    private static IEnumerable<CutRate> WoodCutting() => Rates(MaterialFamily.Wood,
    [
        (3, 2_500, 0, 1, 0.5), (18, 8_000, 0, 0.12, 4),
    ]);

    // Research 1, 2.2: router prices per meter at 3 and 5 mm; formex above 5 mm is assumed. Router
    // feeds: research 2, 3.4, halved or less where the sheet takes more than one pass.
    private static IEnumerable<CutRate> PanelCutting() =>
    [
        .. Rates(MaterialFamily.AluComposite, [(3, 4_800, 0, 1.1, 3), (4, 5_100, 0, 1.1, 3)]),
        .. Rates(MaterialFamily.Formex,
            [(2, 4_800, 0, 1.65, 2), (3, 4_800, 0, 1.65, 2), (5, 5_100, 0, 0.8, 3), (10, 8_000, 0, 0.4, 5)]),
    ];

    private static IEnumerable<CutRate> Rates(MaterialFamily family,
        (double Thickness, long PerMeter, long PerPierce, double Speed, double Seconds)[] rows) =>
        rows.Select(row => new CutRate
        {
            Family = family,
            ThicknessMm = row.Thickness,
            PerMeterVnd = row.PerMeter,
            PerPierceVnd = row.PerPierce,
            MetersPerMinute = row.Speed,
            PierceSeconds = row.Seconds,
        });

    private static string Plain(double thickness) => thickness.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Thin metal is always named with one decimal: "1.0".</summary>
    private static string Thin(double thickness) => thickness.ToString("0.0", CultureInfo.InvariantCulture);
}
