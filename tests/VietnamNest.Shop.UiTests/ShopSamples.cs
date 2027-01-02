using OpenNest.Product;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;
using Region = VietnamNest.Shop.Shapes.Region;

namespace VietnamNest.Shop.UiTests;

/// <summary>A week of work in a small shop: made-up customers, long names and every status among them.</summary>
internal static class ShopSamples
{
    public const string Acrylic = "mica-sua-3";

    public static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    public static void Fill(ShopSession session)
    {
        session.Profiles.Save(new ShopProfile
        {
            Name = "Quảng cáo Minh Anh",
            Address = "12 ngõ 34 đường Ví Dụ, phường Mẫu, Hà Nội",
            Phone = "0900 000 000",
            Email = "xuong@example.com",
            TaxCode = "0100000000",
            PaymentNote = "Ngân hàng Ví Dụ, số tài khoản 000 000 000\nChủ tài khoản: NGUYEN VAN A",
            QuoteTerms = "Báo giá có hiệu lực 15 ngày.\nĐặt cọc 50% khi chốt mẫu.",
        });
        FillOrders(session);
        FillShelf(session);
    }

    public static Order Sign(string customer, string text, OrderStatus status, long price, int? dueInDays = null) =>
        new()
        {
            Id = "",
            Number = "",
            Status = status,
            DueOn = dueInDays is { } days ? Today.AddDays(days) : null,
            Customer = new Customer { Name = customer, Phone = "0900 111 222" },
            Signs = [SpecOf(text)],
            UsesSamplePrices = true,
            Quote = new Quote
            {
                Lines =
            [
                new QuoteLine { Description = $"Biển “{text}”, mica sáng mặt", Unit = "bộ", UnitPriceVnd = price,
                    CostVnd = price * 62 / 100 },
                new QuoteLine { Description = "Lắp đặt tại chỗ, có giàn giáo", Unit = "lần", UnitPriceVnd = 800_000,
                    CostVnd = 500_000 },
            ],
                VatPercent = 10,
            },
        };

    public static SignSpec SpecOf(string text) => new()
    {
        Name = text,
        Construction = SignConstructions.Defaults().First(),
        Lines =
        [
            new SignLine
            {
                Text = text,
                CapHeightMm = 300,
                Font = new FontChoice("DejaVu Sans", "Bold",
                    Path.Combine(AppContext.BaseDirectory, "Fonts", "DejaVuSans-Bold.ttf")),
            },
        ],
    };

    /// <summary>One sheet with one square part, leaving most of it free.</summary>
    public static CutPlan PlanOnOneSheet(string materialId = Acrylic)
    {
        var part = new CutPart
        {
            Id = "A-mat-1",
            Name = "Mặt chữ A",
            Shape = Region.Rectangle(0, 0, 400, 400),
            MaterialId = materialId
        };
        var stock = new SheetStock
        {
            Id = "tam",
            Name = "Tấm",
            MaterialId = materialId,
            LengthMm = 2440,
            WidthMm = 1220,
            PriceVnd = 892_000
        };
        return new CutPlan(materialId, [new CutSheet(1, stock, [new PlacedPart(part, 10, 10, 0)])], []);
    }

    private static void FillOrders(ShopSession session)
    {
        var orders = session.Orders;
        orders.Create(Sign("Anh Tuấn, quán bia", "BIA HƠI 24H", OrderStatus.Delivered, 5_200_000));
        orders.Create(Sign("Nhà thuốc Đức Tín", "NHÀ THUỐC ĐỨC TÍN", OrderStatus.InProduction, 14_850_000, 2));
        orders.Create(Sign("Công ty TNHH Một thành viên Thương mại và Dịch vụ Ăn uống Hương Quê Việt Nam",
            "NHÀ HÀNG HƯƠNG QUÊ, MÓN NGON BA MIỀN", OrderStatus.Accepted, 46_300_000, -1));
        orders.Create(Sign("Tiệm vàng Kim Bảo", "TIỆM VÀNG KIM BẢO", OrderStatus.Cut, 28_400_000, 0));
        orders.Create(Sign("Chị Lan, trà sữa", "TRÀ SỮA MÂY", OrderStatus.Cancelled, 3_900_000));
        orders.Create(Flanges());
        orders.Create(Sign("Quán Cà Phê An", "CÀ PHÊ AN", OrderStatus.Quoted, 6_480_000, 6));
        orders.Create(Sign("", "PHỞ GIA TRUYỀN", OrderStatus.Quoted, 9_700_000));
    }

    private static Order Flanges() => new()
    {
        Id = "",
        Number = "",
        Status = OrderStatus.Accepted,
        DueOn = Today.AddDays(1),
        Customer = new Customer { Name = "Cơ khí Hoàng Long", Phone = "0900 333 444", Kind = CustomerKind.Trade },
        Laser = new LaserJob
        {
            Items =
            [
                new LaserItem
                {
                    Name = "Mặt bích 200",
                    Shape = Region.Rectangle(0, 0, 200, 200).Subtract(Region.Circle(100, 100, 40)),
                    MaterialId = "thep-3",
                    Quantity = 40,
                },
            ],
        },
        Quote = new Quote
        {
            Lines = [new QuoteLine { Description = "Cắt Thép SS400 3 mm", Unit = "m", Quantity = 42.05,
                UnitPriceVnd = 6_000, CostVnd = 150_000 }],
            DiscountPercent = 5,
        },
    };

    private static void FillShelf(ShopSession session)
    {
        var shelf = session.Offcuts;
        shelf.Add(Acrylic, Region.Rectangle(0, 0, 1220, 740), "Kệ 1");
        shelf.Add("alu-3", Region.Rectangle(0, 0, 1500, 610), "Dựng tường");
        shelf.Add("formex-5", Region.Rectangle(0, 0, 900, 600).Subtract(Region.Rectangle(500, 300, 400, 300)),
            "Kệ 2, ngăn dưới");
        shelf.Add("inox-vang-guong-0.8", Region.Rectangle(0, 0, 640, 480), "Kệ 3");
        shelf.Add("thep-3", Region.Rectangle(0, 0, 820, 410));
        var held = shelf.Add(Acrylic, Region.Rectangle(0, 0, 600, 400), "Kệ 1");
        shelf.Reserve(held.Id, session.Orders.List().Orders[^1].Number);
        var used = shelf.Add("formex-5", Region.Rectangle(0, 0, 500, 400), "Kệ 2");
        shelf.MarkUsed(used.Id);
    }
}
