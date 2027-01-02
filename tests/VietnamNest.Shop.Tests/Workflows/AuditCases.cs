using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Tests.Signs;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>An order for the audit: real shop names, every construction, hard accents and awkward typing.</summary>
internal sealed record AuditCase(string Name, IReadOnlyList<SignSpec> Signs);

/// <summary>Over sixty orders a shop could get, spread over the fonts that are on this computer.</summary>
internal static class AuditCases
{
    private static readonly string[] WantedFonts =
    [
        "arial.ttf", "arialbd.ttf", "timesbd.ttf", "tahomabd.ttf", "verdanab.ttf", "segoeuib.ttf", "calibrib.ttf",
        "cambriab.ttf", "comicbd.ttf", "consolab.ttf", "courbd.ttf", "times.ttf", "seguisb.ttf", "palab.ttf",
    ];

    private static readonly (string Text, double Height)[] Names =
    [
        ("PHỞ BẾP CỔ", 300), ("TIỆM TRÀ NGUYỄN DỖ", 200), ("KỲ DUYỆT SPA", 400), ("HỦ TIẾU MỸ THO", 250),
        ("BÁNH MÌ ẶT ẾCH", 150), ("Kẹo Dừa Bến Tre", 300), ("Kim Bảo & Con", 500), ("ĂN VẶT CÔ BA", 120),
        ("Sửa Xe 24/7", 350), ("Mỹ Phẩm Thỏ Ngọc", 200), ("TRẺ EM 365", 600), ("Cà-phê Gõ Cửa", 250),
        ("GỖ ĐỒNG KỴ", 450), ("CƠ KHÍ A.B.C", 300), ("HOÀNG YẾN", 800), ("MÍA SẠCH 10K", 80),
    ];

    public static IReadOnlyList<AuditCase> All(PriceBook prices)
    {
        var fonts = Fonts();
        var kinds = SignConstructions.Defaults(prices);
        var cases = new List<AuditCase>();
        // Every construction meets every font and every size sooner or later.
        for (var i = 0; i < 48; i++)
        {
            var (text, height) = Names[(i * 5 + i / 16) % Names.Length];
            var kind = kinds[i % kinds.Count];
            var spec = Of(kind, Line(text, height, fonts[(i * 3 + i / 8) % fonts.Count])) with
            {
                Quantity = i % 7 == 3 ? 2 : 1,
                Panel = i % 5 == 2 && !kind.IsPanel ? new PanelSpec(0, 0, "alu-3") : null,
                FaceColor = TakesColor(kind) ? "đỏ" : "",
            };
            cases.Add(new($"{i:00}-{kind.Id}-{height:0}", [spec]));
        }
        cases.AddRange(Hard(kinds, fonts));
        return cases;
    }

    /// <summary>The sizes of a panel that was asked for without one.</summary>
    public static SignSpec WithPanel(SignSpec spec, SignArtwork artwork) =>
        spec.Panel is not { WidthMm: 0 } panel ? spec : spec with
        {
            Panel = new PanelSpec(Math.Ceiling(artwork.WidthMm / 10) * 10 + 200,
                Math.Ceiling(artwork.HeightMm / 10) * 10 + 160, panel.MaterialId),
        };

    private static IEnumerable<AuditCase> Hard(IReadOnlyList<SignConstruction> kinds,
        IReadOnlyList<FontChoice> fonts)
    {
        var (bold, other) = (TestFonts.Choice(TestFonts.Bold), fonts[0]);
        foreach (var kind in kinds)
            yield return new($"dau-kho-{kind.Id}", [Of(kind, Line("ỂỖỬẶỴ ỡợỹ", 400, bold))]);
        foreach (var kind in kinds.Where(kind => kind.Id is "mica-sang-formex" or "inox-mat-mica" or "alu-khoet"))
        {
            yield return new($"rat-lon-{kind.Id}", [Of(kind, Line("VẼ", 1500, other))]);
            yield return new($"lon-{kind.Id}", [Of(kind, Line("SPA", 1000, bold))]);
        }
        var (formex, aluminum, flat, core, cutOut) = (kinds[0], kinds[1], kinds[7], kinds[5], kinds[6]);
        yield return new("hai-mau",
        [
            Of(flat, Line("MỞ CỬA", 200, bold)) with { FaceColor = "đỏ" },
            Of(flat, Line("ĐÓNG CỬA", 200, bold)) with { FaceColor = "xanh dương" },
            Of(core, Line("GIẢM 50%", 150, bold)) with { FaceColor = "đỏ" },
        ]);
        yield return new("ba-bien",
        [
            Of(formex, Line("QUÁN ẤM", 400, bold), Line("bún phở & cơm", 150, other)),
            Of(aluminum, Line("QUÁN ẤM", 400, bold)) with { Quantity = 2 },
            Of(cutOut, Line("Ấm", 250, other)),
        ]);
        yield return new("ba-dong", [Of(aluminum, Line("NHÀ THUỐC", 300, other), Line("ĐỨC TÍN", 450, bold),
            Line("ĐT: 0900 000 001", 120, other) with { Align = TextAlign.Left })]);
        yield return new("trung-chu", [Of(formex, Line("OOOO 0000 AAAA", 200, bold)) with { Quantity = 5 }]);
        yield return new("khoang-trang", [Of(aluminum, Line("   PHỞ   BÒ   ", 300, bold))]);
        yield return new("nfd", [Of(aluminum, Line("PHỞ BẾP CỔ".Normalize(System.Text.NormalizationForm.FormD), 300,
            bold))]);
        yield return new("dai-60", [Of(core, Line("CÔNG TY TNHH THƯƠNG MẠI DỊCH VỤ XÂY DỰNG NGUYỄN HOÀNG PHÚC ÂN",
            100, other))]);
        yield return new("cuc-nho", [Of(flat, Line("Mời vào", 20, bold))]);
        yield return new("nen-hai-tam", [Of(aluminum, Line("SIÊU THỊ ĐIỆN MÁY", 400, other)) with
        {
            Panel = new PanelSpec(6000, 1400, "alu-3"),
        }]);
        yield return new("khit-chu", [Of(cutOut, Line("ỐC ĐẢO", 300, bold) with { LetterSpacingMm = -6 })]);
        yield return new("logo-nhom", [Logo(aluminum, 600)]);
        yield return new("logo-khoet", [Logo(cutOut, 600)]);
        yield return new("logo-nghin-manh", [Dots(flat)]);
        yield return new("nen-sat-chu", [Of(cutOut, Line("BIA HƠI", 300, other)) with
        {
            Panel = new PanelSpec(2000, 420, "alu-3"),
        }]);
    }

    /// <summary>A ring with a star and three dots: small loose shapes in a large drawing.</summary>
    private static SignSpec Logo(SignConstruction kind, double height) => Of(kind) with
    {
        Artwork = new ArtworkFile("logo.dxf",
        [
            SignSamples.O(600).Paths, SignSamples.Star(220).Move(190, 190).Paths,
            .. Enumerable.Range(0, 3).Select(i => Region.Circle(700 + 90 * i, 60, 25).Paths),
        ], height),
    };

    /// <summary>A thousand pieces, as a traced picture gives.</summary>
    private static SignSpec Dots(SignConstruction kind) => Of(kind) with
    {
        Artwork = new ArtworkFile("anh-do-lai.svg", Enumerable.Range(0, 1000)
            .Select(i => Region.Circle(i % 50 * 30, i / 50 * 30, 6 + i % 7).Paths).ToList(), 600),
    };

    private static List<FontChoice> Fonts()
    {
        var system = new InstalledFonts().List().Where(font => font.Vietnamese == VietnameseSupport.FullUnicode).ToList();
        var wanted = WantedFonts.Select(name => system.Find(font =>
            string.Equals(Path.GetFileName(font.FilePath), name, StringComparison.OrdinalIgnoreCase)))
            .OfType<InstalledFont>().ToList();
        var more = system.Where(font => !font.IsItalic && !wanted.Exists(known => known.Family == font.Family))
            .DistinctBy(font => font.Family);
        return [.. wanted.Concat(more).Take(12).Select(font => font.ToChoice()), TestFonts.Choice(TestFonts.Regular)];
    }

    private static bool TakesColor(SignConstruction kind) =>
        kind.Layers[0].MaterialId.StartsWith("mica-mau", StringComparison.Ordinal);

    private static SignSpec Of(SignConstruction kind, params SignLine[] lines) =>
        new() { Construction = kind, Lines = lines };

    private static SignLine Line(string text, double height, FontChoice font) =>
        new() { Text = text, CapHeightMm = height, Font = font };
}
