using System.Runtime.CompilerServices;
using Clipper2Lib;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Sizes of a shape, measured once: the table asks again after every key pressed.</summary>
public sealed class ShapeMeasure
{
    private static readonly ConditionalWeakTable<Region, ShapeMeasure> Known = new();

    private ShapeMeasure(Region shape)
    {
        WidthMm = shape.Width;
        HeightMm = shape.Height;
        AreaMm2 = shape.Area;
        CutMeters = shape.Perimeter / 1000;
        Pierces = shape.Paths.Count;
        SmallestHoleMm = shape.Paths.Where(path => !Clipper.IsPositive(path)).Select(Clipper.GetBounds)
            .Select(bounds => Math.Min(bounds.right - bounds.left, bounds.bottom - bounds.top))
            .Cast<double?>().Min();
    }

    public double WidthMm { get; }
    public double HeightMm { get; }
    public double AreaMm2 { get; }
    public double CutMeters { get; }

    /// <summary>One for the outline and one for every hole.</summary>
    public int Pierces { get; }

    /// <summary>The narrow side of the narrowest hole; null when there is none.</summary>
    public double? SmallestHoleMm { get; }

    public static ShapeMeasure Of(Region shape) => Known.GetValue(shape, region => new ShapeMeasure(region));

    /// <summary>False when no sheet the shop buys holds it laid straight.</summary>
    public bool FitsOn(SheetMaterial material)
    {
        var (longSide, shortSide) = (Math.Max(WidthMm, HeightMm), Math.Min(WidthMm, HeightMm));
        return material.Sizes.Count == 0 || material.Sizes.Any(size =>
            longSide <= Math.Max(size.LengthMm, size.WidthMm) && shortSide <= Math.Min(size.LengthMm, size.WidthMm));
    }
}
