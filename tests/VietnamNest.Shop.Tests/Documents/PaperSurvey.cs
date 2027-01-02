using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Importing;
using VietnamNest.Shop.Tests.Workflows;
using VietnamNest.Shop.Workflows;
using static VietnamNest.Shop.Tests.Documents.DocumentSamples;

namespace VietnamNest.Shop.Tests.Documents;

/// <summary>
/// Prints every paper of a cutting order, a sign order and an order with very long names, for someone to look at.
/// Runs only where SHOP_PAPERS names a folder for them.
/// </summary>
[Collection(TimedTests.Name)]
public sealed class PaperSurvey
{
    private const string LongName = "Công ty trách nhiệm hữu hạn một thành viên thương mại dịch vụ quảng cáo và "
        + "xây lắp Nguyễn Trường Thịnh chi nhánh phía Bắc";

    private static readonly string? Folder = Environment.GetEnvironmentVariable("SHOP_PAPERS");

    [Fact]
    public async Task Papers_Are_Printed_To_Look_At()
    {
        if (Folder is null)
            return;
        using var floor = new ShopFloor();
        await PrintCutting(floor.Session);
        await PrintSigns(floor.Session);
        PrintLongLists();
        var labels = Enumerable.Range(1, 9).Select(i => Offcut(i, i % 4 == 0 ? LShape : null)).ToList();
        ShopDocuments.WriteOffcutLabels([.. labels, labels[0] with { Shelf = "Kệ trong cùng, tầng trên, sau máy" }],
            Prices, PathOf("tem-tam-thua"));
    }

    private static async Task PrintCutting(ShopSession session)
    {
        var flange = Sample.Import("mặt bích inox304 3mm x10.dxf").Pieces[0].Shape;
        var bracket = Sample.Import("repeats.dxf").Pieces.Select(piece => piece.Shape).MinBy(shape => shape.Area)!;
        var bend = QuoteBuilder.Extra("Chấn 4 đường, góc 90 độ", 250_000, 120_000);
        var laser = new LaserJob
        {
            Items =
            [
                new LaserItem { Name = "Mặt bích M12", Shape = flange, MaterialId = "inox-304-2b-3", Quantity = 40 },
                new LaserItem { Name = "Ke góc", Shape = bracket, MaterialId = "thep-3", Quantity = 120 },
                new LaserItem
                {
                    Name = "Tấm đế máy có tên file rất dài bản sửa lần thứ 3 ngày 28-12 gửi lại",
                    Shape = Region.Rectangle(0, 0, 420, 300).Subtract(Region.Circle(210, 150, 60)),
                    MaterialId = "thep-3",
                    Quantity = 6,
                },
            ],
            SheetCharge = SheetCharge.WholeSheets,
            Rush = true,
            Extras = [bend],
        };
        var layout = await session.LayOutAsync([], laser, new Customer(), ShopFloor.Quick, null, default);
        var order = Order() with
        {
            Laser = laser,
            Quote = session.QuoteFor(layout, [], laser.Extras),
            CutPlans = layout.Plans,
        };
        ShopDocuments.WriteQuote(order, Workshop, [], PathOf("cat-bao-gia"));
        ShopDocuments.WriteProductionTicket(order, Workshop, [], layout.Plans, Prices, PathOf("cat-phieu-san-xuat"));
        ShopDocuments.WriteCuttingSheets(order, layout.Plans, Prices, PathOf("cat-so-do-cat"));
        ShopDocuments.WriteDeliveryNote(order, Workshop, PathOf("cat-phieu-giao"));
        File.WriteAllText(Path.Combine(Folder!, "cat-tin-nhan.txt"), QuoteMessage.For(order, Workshop));
    }

    private static async Task PrintSigns(ShopSession session)
    {
        var spec = ShopFloor.Sign("mica-sang-formex", ("NHÀ THUỐC ĐỨC TÍN", 300)) with
        {
            Panel = new PanelSpec(4200, 900, "alu-3"),
        };
        var second = ShopFloor.Sign("mica-formex", ("Mở cửa 7:00 - 22:00", 80)) with { Quantity = 2 };
        var layout = await session.LayOutAsync([spec, second], null, new Customer(), ShopFloor.Quick, null, default);
        var builds = layout.Signs.Select(sign => sign.Build).ToList();
        var order = Order() with
        {
            Signs = [spec, second],
            Quote = session.QuoteFor(layout, [], [QuoteBuilder.Extra("Lắp đặt tại chỗ", 800_000, 500_000)]),
            CutPlans = layout.Plans,
        };
        ShopDocuments.WriteQuote(order, Workshop, builds, PathOf("bien-bao-gia"));
        ShopDocuments.WriteProductionTicket(order, Workshop, builds, layout.Plans, Prices,
            PathOf("bien-phieu-san-xuat"));
        ShopDocuments.WriteCuttingSheets(order, layout.Plans, Prices, PathOf("bien-so-do-cat"));
        ShopDocuments.WriteDeliveryNote(order, Workshop, PathOf("bien-phieu-giao"));
        ShopDocuments.WriteInstallTemplate(builds[0], Workshop, new TemplateSettings(), PathOf("bien-giay-can"));
        ShopDocuments.WriteInstallTemplate(builds[0], Workshop, new TemplateSettings { Paper = TemplatePaper.A4 },
            PathOf("bien-giay-can-a4"));
        File.WriteAllText(Path.Combine(Folder!, "bien-tin-nhan.txt"), QuoteMessage.For(order, Workshop));
    }

    private static void PrintLongLists()
    {
        var items = Enumerable.Range(1, 60).Select(i => new LaserItem
        {
            Name = i % 7 == 0 ? $"{LongName} chi tiết số {i}" : $"CT-{i:000}",
            Shape = Region.Rectangle(0, 0, 40 + i, 30).Subtract(Region.Circle(20, 15, 8)),
            MaterialId = "thep-3",
            Quantity = i,
        }).ToList();
        var extras = Enumerable.Range(1, 55).Select(i =>
            QuoteBuilder.Extra(i % 9 == 0 ? LongName : $"Hạng mục thêm số {i}", 100_000 + i, 50_000)).ToList();
        var laser = new LaserJob { Items = items, SheetCharge = SheetCharge.UsedArea, Extras = extras };
        var order = Order() with
        {
            Laser = laser,
            Notes = string.Join(" ", Enumerable.Repeat("Khách dặn gọi trước khi giao, cổng sau.", 12)),
            Customer = new Customer { Name = LongName, Phone = "0900 000 002, 0900 000 003", Address = LongName },
            Quote = QuoteBuilder.ForLaser(LaserPricer.Estimate(laser, [], Prices), extras, Prices),
        };
        var shop = Workshop with { Name = LongName, Address = LongName };
        ShopDocuments.WriteQuote(order, shop, [], PathOf("dai-bao-gia"));
        ShopDocuments.WriteProductionTicket(order, shop, [], [], Prices, PathOf("dai-phieu-san-xuat"));
        ShopDocuments.WriteDeliveryNote(order, shop, PathOf("dai-phieu-giao"));
    }

    private static string PathOf(string name)
    {
        Directory.CreateDirectory(Folder!);
        return Path.Combine(Folder!, name + ".pdf");
    }
}
