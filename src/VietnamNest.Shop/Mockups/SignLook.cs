using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>How a surface gives light back.</summary>
public enum Finish
{
    /// <summary>Foam board and other dull sheets.</summary>
    Matte,

    /// <summary>Painted metal and aluminum composite.</summary>
    Painted,

    /// <summary>Acrylic: even color under a clear gloss.</summary>
    Glossy,

    /// <summary>Hairline stainless steel.</summary>
    Brushed,

    /// <summary>Polished stainless steel and mirror acrylic.</summary>
    Mirror,
}

public readonly record struct Surface(Finish Finish, Rgb Color)
{
    public static Finish FinishOf(MaterialFamily family) => family switch
    {
        MaterialFamily.Acrylic => Finish.Glossy,
        MaterialFamily.AcrylicMirror or MaterialFamily.StainlessMirror => Finish.Mirror,
        MaterialFamily.Stainless or MaterialFamily.Aluminium => Finish.Brushed,
        MaterialFamily.AluComposite or MaterialFamily.Steel or MaterialFamily.Galvanized => Finish.Painted,
        _ => Finish.Matte,
    };
}

/// <summary>The surfaces of one sign and how far they stand out, ready to be drawn.</summary>
public sealed record SignLook
{
    public required Surface Face { get; init; }
    public required Surface Side { get; init; }

    /// <summary>The metal ring around the face, with its width; null without one.</summary>
    public (Surface Surface, double WidthMm)? Rim { get; init; }

    /// <summary>The panel behind or around the letters; null when they stand on the wall.</summary>
    public Surface? Panel { get; init; }

    /// <summary>From the back of the letters to their front.</summary>
    public required double DepthMm { get; init; }

    /// <summary>The front sheet's own edge, which shows along the top of the sides; zero when it sits inside.</summary>
    public double FaceEdgeMm { get; init; }

    public Lighting Lighting { get; init; }

    private static readonly Surface Foam = new(Finish.Matte, new Rgb(238, 238, 234));
    private static readonly Surface Steel = new(Finish.Brushed, new Rgb(196, 200, 204));
    private static readonly Surface Aluminum = new(Finish.Painted, new Rgb(205, 209, 213));

    /// <param name="face">The color people see from the front.</param>
    /// <param name="panel">The color of the panel, if there is one.</param>
    public static SignLook Of(SignBuild build, PriceBook prices, Rgb face, Rgb panel)
    {
        var construction = build.Spec.Construction;
        var front = construction.Layers.FirstOrDefault(layer => layer.Role is LayerRole.Face or LayerRole.Diffuser);
        var faceSurface = SurfaceOf(front?.MaterialId, face, prices);
        // Mirror sides are made of the same sheet as the face, and painted ones get the same paint.
        var side = SideOf(construction, prices) ?? faceSurface;
        var rim = construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Rim);
        var panelId = construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Panel)?.MaterialId
            ?? build.Spec.Panel?.MaterialId;
        return new SignLook
        {
            Face = faceSurface,
            Side = side,
            Rim = rim is null ? null : (side, rim.RimWidthMm),
            Panel = panelId is null ? null : SurfaceOf(panelId, panel, prices),
            DepthMm = construction.IsPanel ? 0 : DepthOf(build, prices),
            FaceEdgeMm = front is { OffsetMm: 0 } && faceSurface.Finish is Finish.Glossy or Finish.Mirror
                ? ThicknessOf(front?.MaterialId, prices) : 0,
            Lighting = construction.Lighting,
        };
    }

    private static Surface SurfaceOf(string? materialId, Rgb color, PriceBook prices) =>
        new(Surface.FinishOf(prices.Material(materialId ?? "")?.Family ?? MaterialFamily.Acrylic), color);

    /// <summary>Null when the sides look like the face.</summary>
    private static Surface? SideOf(SignConstruction construction, PriceBook prices)
    {
        if (construction.ReturnMaterialId is not { } id)
            return construction.Layers.Any(layer => layer.Role == LayerRole.Core) ? Foam : null;
        var sheet = prices.Returns.FirstOrDefault(material => material.Id == id)?.SheetMaterialId;
        var family = prices.Material(sheet ?? "")?.Family;
        if (id.Contains("formex") || family == MaterialFamily.Formex)
            return Foam;
        if (id.Contains("nhom") || family == MaterialFamily.Aluminium)
            return Aluminum;
        return id.Contains("inox") && !IsMirrorFace(construction, prices) ? Steel : null;
    }

    private static bool IsMirrorFace(SignConstruction construction, PriceBook prices) => construction.Layers
        .Where(layer => layer.Role is LayerRole.Face or LayerRole.Rim)
        .Any(layer => prices.Material(layer.MaterialId)?.Family == MaterialFamily.StainlessMirror);

    /// <summary>A flat letter is as deep as its sheets on each other.</summary>
    private static double DepthOf(SignBuild build, PriceBook prices) => build.ReturnDepthMm > 0
        ? build.ReturnDepthMm
        : build.Spec.Construction.Layers.Where(layer => layer.Role is LayerRole.Face or LayerRole.Core)
            .Sum(layer => ThicknessOf(layer.MaterialId, prices));

    private static double ThicknessOf(string? materialId, PriceBook prices) =>
        prices.Material(materialId ?? "")?.ThicknessMm ?? 3;
}
