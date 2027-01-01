using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using static VietnamNest.Shop.Tests.Documents.DocumentSamples;

namespace VietnamNest.Shop.Tests.Documents;

public class Gallery
{
    [Fact]
    public void WriteAll()
    {
        if (Environment.GetEnvironmentVariable("PAPERS") is not { Length: > 0 } folder)
            return;
        Directory.CreateDirectory(folder);
        string At(string name) => Path.Combine(folder, name + ".pdf");
        var logo = Environment.GetEnvironmentVariable("LOGO");
        var shop = Workshop with { LogoPath = logo };
        var cafe = Sign(quantity: 2, second: "ĐẶC SẢN BUÔN MA THUỘT");
        var panel = Sign("NHÀ THUỐC AN", 250, "mica-sang-formex", panel: new PanelSpec(3200, 700, "alu-3"));
        var hole = Sign("TRÀ SỮA", 200, "alu-khoet");
        var halo = Sign("HOTEL", 600, "inox-hat-chan");
        ShopDocuments.WriteQuote(Order(cafe), shop, [cafe], At("quote1"));
        ShopDocuments.WriteQuote(Order(panel, hole) with { UsesSamplePrices = false }, Workshop, [panel, hole], At("quote2"));
        ShopDocuments.WriteProductionTicket(Order(cafe), shop, [cafe], Plans(cafe), Prices, At("ticket1"));
        ShopDocuments.WriteProductionTicket(Order(panel, hole), shop, [panel, hole], Plans(panel, hole), Prices, At("ticket2"));
        ShopDocuments.WriteDeliveryNote(Order(cafe), shop, At("delivery"));
        ShopDocuments.WriteCuttingSheets(Order(cafe), Plans(cafe), Prices, At("cutting"));
        ShopDocuments.WriteOffcutLabels(Enumerable.Range(1, 9).Select(i => Offcut(i, i % 3 == 0 ? LShape : null)).ToList(), Prices, At("offcuts"));
        ShopDocuments.WriteInstallTemplate(cafe, shop, new TemplateSettings(), At("roll"));
        ShopDocuments.WriteInstallTemplate(halo, shop, new TemplateSettings { RollWidthMm = 600 }, At("roll2"));
        ShopDocuments.WriteInstallTemplate(panel, shop, new TemplateSettings { Paper = TemplatePaper.A4 }, At("a4"));
        ShopDocuments.WriteInstallTemplate(cafe, shop, new TemplateSettings { Paper = TemplatePaper.A3 }, At("a3"));
        var laser = Order() with
        {
            Laser = new LaserJob
            {
                Items = Enumerable.Range(1, 18).Select(i => new LaserItem
                {
                    Name = $"Mặt bích {i}", MaterialId = "thep-3", Quantity = 4 * i,
                    Shape = Region.Circle(0, 0, 40 + 5 * i).Subtract(Region.Circle(0, 0, 10 + 3 * i)),
                }).ToList(),
            },
        };
        ShopDocuments.WriteQuote(laser, shop, [], At("quote-laser"));
        ShopDocuments.WriteProductionTicket(laser, shop, [], [], Prices, At("ticket-laser"));
    }
}
