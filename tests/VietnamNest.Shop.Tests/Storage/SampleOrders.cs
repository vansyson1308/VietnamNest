using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Storage;

internal static class SampleOrders
{
    public static Order Simple(string customer = "Quán Cà Phê An", string phone = "0912 345 678") => new()
    {
        Id = "",
        Number = "",
        Customer = new Customer { Name = customer, Phone = phone },
        Quote = new Quote { Lines = [new QuoteLine { Description = "Biển", UnitPriceVnd = 2_450_000 }] },
    };

    /// <summary>An order that fills every kind of field, with 200 copies of a round part on one sheet.</summary>
    public static Order Full()
    {
        var ring = Region.Circle(0, 0, 50.12345).Subtract(Region.Circle(0, 0, 20));
        var part = new CutPart
        {
            Id = "A-mat-1",
            Name = "Mặt chữ Ế, dấu sắc",
            Shape = ring,
            MaterialId = "mica-sua-3",
            Quantity = 200,
            Marks = [new MarkPath([new PointD(1.00004, -2), new PointD(3, 4)], false)],
        };
        var stock = new SheetStock
        {
            Id = "tam",
            Name = "Tấm",
            MaterialId = "mica-sua-3",
            LengthMm = 2440,
            WidthMm = 1220,
            Outline = Region.Rectangle(0, 0, 2440, 1220).Subtract(Region.Rectangle(2000, 800, 440, 420)),
        };
        var placed = Enumerable.Range(0, 200)
            .Select(i => new PlacedPart(part, 60 + i % 20 * 110, 60 + i / 20 * 110, i * Math.PI / 7)).ToList();
        var logo = new ArtworkFile("logo.dxf", [[[new(0, 0), new(10, 0), new(10, 10)]]], 100);
        return Simple() with
        {
            Notes = "Giao trước 9h, gọi \"chị Lan\"",
            DueOn = new DateOnly(2027, 2, 1),
            Status = OrderStatus.InProduction,
            Signs =
            [
                new SignSpec
                {
                    Name = "CÀ PHÊ AN",
                    Lines = [new SignLine { Text = "CÀ PHÊ", Font = new FontChoice("Arial", "Bold", "arial.ttf") }],
                    Artwork = logo,
                    Construction = new SignConstruction
                    {
                        Id = "mica-sang-formex",
                        Name = "Mica sáng mặt",
                        Layers = [new SignLayer { Role = LayerRole.Face, MaterialId = "mica-sua-3", OffsetMm = -0.3 }],
                        Lighting = Lighting.Front,
                    },
                    Panel = new PanelSpec(3000, 800, "alu-3"),
                },
            ],
            Laser = new LaserJob
            {
                Items = [new LaserItem { Name = "Vòng", Shape = ring, MaterialId = "thep-3", Quantity = 4 }],
                SheetCharge = SheetCharge.UsedArea,
                Rush = true,
            },
            CutPlans =
            [
                new CutPlan("mica-sua-3", [new CutSheet(1, stock, placed)], [new UnplacedPart(part, 2, "Hết tấm")]),
            ],
            UsesSamplePrices = true,
        };
    }
}
