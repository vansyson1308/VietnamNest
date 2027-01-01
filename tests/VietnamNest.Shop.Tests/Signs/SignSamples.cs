using Clipper2Lib;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Signs;

/// <summary>Letters drawn from simple shapes, one unit high, so no font is needed.</summary>
internal static class SignSamples
{
    public const double Stroke = 0.2;

    public static Region I(double height) => Region.Rectangle(0, 0, Stroke * height, height);

    public static Region L(double height) => I(height).Union(Region.Rectangle(0, 0, 0.6 * height, Stroke * height));

    public static Region T(double height) => Region.Rectangle(0, 0.8 * height, 0.7 * height, Stroke * height)
        .Union(Region.Rectangle(0.25 * height, 0, Stroke * height, height));

    public static Region E(double height) => L(height)
        .Union(Region.Rectangle(0, 0.4 * height, 0.5 * height, Stroke * height))
        .Union(Region.Rectangle(0, 0.8 * height, 0.6 * height, Stroke * height));

    public static Region O(double height) => Region.Circle(height / 2, height / 2, height / 2)
        .Subtract(Region.Circle(height / 2, height / 2, (0.5 - Stroke) * height));

    /// <summary>A capital A with a flat top and a closed counter.</summary>
    public static Region A(double height)
    {
        var outer = Region.From([[new(0, 0), new(0.22, 0), new(0.3, 0.22), new(0.6, 0.22), new(0.68, 0), new(0.9, 0),
            new(0.56, 1), new(0.34, 1)]]);
        var counter = Region.From([[new(0.36, 0.4), new(0.54, 0.4), new(0.45, 0.7)]]);
        return outer.Subtract(counter).Scale(height);
    }

    /// <summary>An S: two arcs of one thickness with square ends.</summary>
    public static Region S(double height)
    {
        var radius = (1 - Stroke) / 4;
        var middle = new PathD();
        for (var degrees = 30; degrees <= 270; degrees += 2)
            middle.Add(On(radius, 0.5 + radius, radius, degrees));
        for (var degrees = 88; degrees >= -150; degrees -= 2)
            middle.Add(On(radius, 0.5 - radius, radius, degrees));
        var scaled = new PathsD { new PathD(middle.Select(p => new PointD(p.x * height, p.y * height))) };
        return Region.From(Clipper.InflatePaths(scaled, Stroke * height / 2, JoinType.Round, EndType.Butt, 2, 4, 0.01));
    }

    public static Region Star(double height)
    {
        var path = new PathD();
        for (var i = 0; i < 10; i++)
            path.Add(On(0.5, 0.5, i % 2 == 0 ? 0.5 : 0.28, 90 + 36 * i));
        return Region.From([path]).Scale(height);
    }

    public static IEnumerable<(string Name, Func<double, Region> Draw)> Letters =>
    [
        ("I", I), ("L", L), ("T", T), ("E", E), ("O", O), ("A", A), ("S", S), ("*", Star),
    ];

    /// <summary>Letters side by side with a fifth of the height between them.</summary>
    public static SignArtwork Row(double height, params (string Text, Region Shape)[] letters)
    {
        var glyphs = new List<SignGlyph>();
        var x = 0.0;
        foreach (var (text, shape) in letters)
        {
            glyphs.Add(new SignGlyph { Text = text, Shape = shape.Move(x - shape.MinX, 0), HeightMm = height });
            x += shape.Width + 0.2 * height;
        }
        return new SignArtwork(glyphs);
    }

    public static SignSpec Spec(string constructionId) =>
        new() { Construction = SignConstructions.Defaults().Single(kind => kind.Id == constructionId) };

    public static PriceBook Prices { get; } = new()
    {
        Materials =
        [
            Sheet("mica-sua-3", MaterialFamily.Acrylic, 3), Sheet("mica-trong-3", MaterialFamily.Acrylic, 3),
            Sheet("mica-mau-2", MaterialFamily.Acrylic, 2), Sheet("formex-5", MaterialFamily.Formex, 5),
            Sheet("formex-10", MaterialFamily.Formex, 10), Sheet("alu-3", MaterialFamily.AluComposite, 3),
            Sheet("inox-304-0.6", MaterialFamily.Stainless, 0.6), Sheet("ton-1.0", MaterialFamily.Galvanized, 1),
        ],
        Returns =
        [
            new() { Id = "thanh-formex-5", Name = "Thành formex", ThicknessMm = 5, SheetMaterialId = "formex-5" },
            new()
            {
                Id = "thanh-nhom-0.6",
                Name = "Nhôm cuộn",
                ThicknessMm = 0.6,
                Heights = [new(40, 15000), new(50, 18000), new(60, 21000), new(80, 28000), new(100, 35000)],
            },
            new() { Id = "thanh-inox-0.6", Name = "Inox", ThicknessMm = 0.6, SheetMaterialId = "inox-304-0.6" },
            new() { Id = "thanh-ton-1.0", Name = "Tôn", ThicknessMm = 1, SheetMaterialId = "ton-1.0" },
        ],
        LedModules =
        [
            Led75,
            new() { Id = "led-6113-1.2", Name = "61 × 13", LengthMm = 61, WidthMm = 13, Watts = 1.2, MaxPerRun = 20 },
        ],
        PowerSupplies = Supplies,
    };

    public static LedModule Led75 =>
        new() { Id = "led-7512-0.72", Name = "75 × 12", LengthMm = 75, WidthMm = 12, Watts = 0.72 };

    public static IReadOnlyList<PowerSupply> Supplies =>
    [
        Supply("nguon-12v5a", 60, 90_000), Supply("nguon-12v10a", 120, 130_000),
        Supply("nguon-12v20a", 240, 190_000), Supply("nguon-12v33a", 400, 250_000),
    ];

    private static PowerSupply Supply(string id, double watts, long price) =>
        new() { Id = id, Name = id, RatedWatts = watts, UsableWatts = 0.8 * watts, PriceVnd = price };

    private static SheetMaterial Sheet(string id, MaterialFamily family, double thickness) => new()
    {
        Id = id,
        Name = id,
        Family = family,
        ThicknessMm = thickness,
        Sizes = [new(1220, 2440, 800_000)],
    };

    private static PointD On(double x, double y, double radius, double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return new PointD(x + radius * cos, y + radius * sin);
    }
}
