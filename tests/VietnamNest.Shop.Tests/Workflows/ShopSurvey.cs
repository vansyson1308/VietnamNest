using System.Diagnostics;
using System.Globalization;
using System.Text;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>
/// Runs the signs shops really make through every step and writes a table and drawings to look at. Takes
/// minutes, so it runs only where SHOP_SURVEY names a folder for them.
/// </summary>
[Collection(TimedTests.Name)]
public sealed class ShopSurvey
{
    private static readonly string? Folder = Environment.GetEnvironmentVariable("SHOP_SURVEY");

    private static readonly double[] Heights = [200, 300, 600];
    private static readonly string[] BoldFonts = ["arialbd.ttf", "timesbd.ttf", "LiberationSans-Bold.ttf"];

    private readonly StringBuilder table = new();
    private readonly List<string> faults = [];

    private sealed record Case(string Name, IReadOnlyList<SignSpec> Signs);

    [Fact]
    public async Task Signs_Come_Out_As_A_Shop_Would_Build_Them()
    {
        if (Folder is null)
            return;
        Directory.CreateDirectory(Folder);
        using var floor = new ShopFloor();
        foreach (var item in Cases())
        {
            await Run(floor, item);
            // Written each time, so that a crash leaves what came before it.
            File.WriteAllText(Path.Combine(Folder, "bang.txt"), table.ToString());
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
    }

    private static IEnumerable<Case> Cases()
    {
        SignLine[] cafe = [Line("CÀ PHÊ", 300), Line("AN", 500)];
        foreach (var kind in SignConstructions.Defaults())
        {
            yield return new($"ca-phe-{kind.Id}", [Of(kind.Id, cafe)]);
            foreach (var height in Heights)
                yield return new($"thuoc-{height}-{kind.Id}", [Of(kind.Id, Line("NHÀ THUỐC ĐỨC TÍN", height))]);
        }
        foreach (var (name, text) in new[]
        {
            ("vang", "TIỆM VÀNG KIM BẢO"), ("pho", "Phở Gia Truyền"), ("so", "24/7 & 365"),
        })
        {
            foreach (var height in Heights)
                yield return new($"{name}-{height}", [Of("mica-sang-formex", Line(text, height))]);
            yield return new($"{name}-inox", [Of("inox-mat-mica", Line(text, 300))]);
        }
        foreach (var path in TestFonts.Vietnamese().Where(path => BoldFonts.Contains(Path.GetFileName(path))))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var line = Line("TIỆM VÀNG KIM BẢO", 300) with { Font = TestFonts.Choice(path) };
            yield return new($"{name}-nhom", [Of("mica-sang-nhom", line)]);
            yield return new($"{name}-formex", [Of("mica-sang-formex", line)]);
        }
        yield return new("hai-bien",
        [
            Of("mica-sang-formex", cafe) with { Panel = new PanelSpec(3000, 1200, "alu-3") },
            Of("mica-formex", Line("Mở cửa 7:00 - 22:00", 80)) with { Quantity = 2 },
        ]);
    }

    private static SignSpec Of(string construction, params SignLine[] lines) =>
        ShopFloor.Sign(construction) with { Lines = lines };

    private static SignLine Line(string text, double height) =>
        new() { Text = text, CapHeightMm = height, Font = TestFonts.Choice(TestFonts.Bold) };

    private async Task Run(ShopFloor floor, Case item)
    {
        var clock = Stopwatch.StartNew();
        foreach (var spec in item.Signs)
            floor.Session.DraftSign(spec, new Customer());
        var drafting = clock.Elapsed;
        clock.Restart();
        var layout = await floor.Session.LayOutAsync(item.Signs, null, new Customer(), new LayoutOptions(), null,
            default);
        Describe(item.Name, layout, drafting, clock.Elapsed);
        File.WriteAllText(Path.Combine(Folder!, item.Name + ".svg"), SignPicture.Of(layout));
        Check(item.Name, () => OrderChecks.HoldsEveryPiece(layout));
        Check(item.Name, () => OrderChecks.ExportsRight(floor.Session, layout));
        Check(item.Name, () => OrderChecks.ReadsWell(layout.Notices));
        foreach (var sign in layout.Signs)
        {
            Check(item.Name, () => OrderChecks.IsLitAndPriced(sign));
            Check(item.Name, () => OrderChecks.ReadsWell(sign.Notices));
        }
    }

    private void Check(string name, Action check)
    {
        try
        {
            check();
        }
        catch (Exception failure)
        {
            faults.Add($"{name}: {failure.GetType().Name} {failure.Message}");
            table.Append($"  !! {failure.Message.ReplaceLineEndings(" / ")}\n");
        }
    }

    private void Describe(string name, JobLayout layout, TimeSpan drafting, TimeSpan nesting)
    {
        table.Append(CultureInfo.InvariantCulture,
            $"\n== {name}: tính {drafting.TotalMilliseconds:0} ms, xếp {nesting.TotalSeconds:0.0} s\n");
        foreach (var sign in layout.Signs)
            Describe(sign);
        foreach (var plan in layout.Plans)
        {
            var sheets = plan.Sheets.Select(sheet => string.Create(CultureInfo.InvariantCulture,
                $"{sheet.Stock.LengthMm:0}x{sheet.Stock.WidthMm:0} {sheet.Usage * 100:0}%"));
            table.Append($"  tấm {plan.MaterialId}: {string.Join(", ", sheets)}\n");
        }
        foreach (var notice in layout.Notices)
            table.Append($"  đơn [{notice.Level}] {notice.Text}\n");
    }

    private void Describe(SignDraft sign)
    {
        var build = sign.Build;
        var letters = build.Artwork.Glyphs.Count;
        var faceArea = build.Artwork.Glyphs.Sum(glyph => glyph.Shape.Area) / 1e6;
        var leds = build.Leds?.Positions.Count ?? 0;
        table.Append(CultureInfo.InvariantCulture,
            $"  {build.Spec.Construction.Id} {build.Artwork.WidthMm:0}x{build.Artwork.HeightMm:0} mm, {letters} chữ, "
            + $"{build.Parts.Sum(part => part.Quantity)} mảnh, mặt {faceArea:0.00} m2, "
            + $"thành {build.ReturnDepthMm:0} mm x {build.ReturnLengthMm / 1000:0.0} m\n");
        if (build.Leds is { } lit)
        {
            table.Append(CultureInfo.InvariantCulture,
                $"  LED {leds} cái ({leds / Math.Max(0.001, faceArea):0}/m2, "
                + $"{(double)leds / Math.Max(1, letters):0.0}/chữ), bước {lit.PitchMm:0}, "
                + $"{lit.Watts:0} W, nguồn {string.Join("+", lit.PowerSupplies)}\n");
        }
        var cost = sign.Estimate.Cost;
        foreach (var group in cost.Lines.GroupBy(line => line.Group))
            table.Append($"  vốn {group.Key}: {VietnameseMoney.Format(group.Sum(line => line.AmountVnd))}\n");
        table.Append($"  vốn tổng {VietnameseMoney.Format(cost.TotalVnd)}\n");
        foreach (var price in sign.Estimate.Prices)
            table.Append($"  bán {price.Name}: {VietnameseMoney.Format(price.UnitVnd)} | {price.VerdictText}\n");
        foreach (var notice in sign.Notices)
            table.Append($"  [{notice.Level}] {notice.Text}\n");
    }
}
