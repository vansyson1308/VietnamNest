using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Cutting;

/// <summary>Made-up pieces shaped like the ones signs are cut from.</summary>
internal static class CutShapes
{
    public const string Mica = "mica-3";

    public static Region LetterO(double radius = 100, double stroke = 30) =>
        Region.Circle(0, 0, radius).Subtract(Region.Circle(0, 0, radius - stroke));

    /// <summary>An O that is not round, its curve broken into chords as a font's would be.</summary>
    public static Region OvalO(double width = 180, double height = 240, double stroke = 35) =>
        Oval(width, height).Subtract(Oval(width - 2 * stroke, height - 2 * stroke));

    public static Region LetterL(double height = 200, double width = 120, double stroke = 35) =>
        Region.From([[new(0, 0), new(width, 0), new(width, stroke), new(stroke, stroke), new(stroke, height),
            new(0, height)]]);

    public static Region Star(double radius = 80)
    {
        var path = new PathD();
        for (var i = 0; i < 10; i++)
        {
            var (sin, cos) = Math.SinCos(Math.PI / 2 + i * Math.PI / 5);
            var reach = i % 2 == 0 ? radius : radius * 0.45;
            path.Add(new PointD(reach * cos, reach * sin));
        }
        return Region.From([path]);
    }

    /// <summary>A small acute accent.</summary>
    public static Region Accent(double size = 30) =>
        Region.From([[new(0, 0), new(size * 0.4, 0), new(size, size), new(size * 0.5, size)]]);

    public static Region Oval(double width, double height)
    {
        var path = new PathD();
        for (var i = 0; i < 240; i++)
        {
            var (sin, cos) = Math.SinCos(2 * Math.PI * i / 240);
            path.Add(new PointD(width / 2 * cos, height / 2 * sin));
        }
        return Region.From([path]);
    }

    public static CutPart Part(string id, Region shape, int quantity = 1, string material = Mica) => new()
    {
        Id = id,
        Name = $"Chi tiết {id}",
        Shape = shape,
        MaterialId = material,
        Quantity = quantity,
    };

    public static SheetStock Sheet(double length = 2440, double width = 1220, string material = Mica,
        int? quantity = null) => new()
        {
            Id = $"{material}-{length}x{width}",
            Name = "Mica 3 mm",
            MaterialId = material,
            LengthMm = length,
            WidthMm = width,
            Quantity = quantity,
        };

    public static SheetStock Offcut(string code, Region outline, string material = Mica) => new()
    {
        Id = code,
        Name = $"Tấm thừa {code}",
        MaterialId = material,
        LengthMm = outline.Width,
        WidthMm = outline.Height,
        Outline = outline,
        OffcutId = code,
        Quantity = 1,
    };

    /// <summary>Limits short enough for a test run.</summary>
    public static NestSettings Quick { get; } = new()
    {
        TimeLimit = TimeSpan.FromSeconds(4),
        SettleTime = TimeSpan.FromSeconds(0.8),
    };
}
