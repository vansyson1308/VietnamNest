using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Signs;

/// <summary>What the shop asked for, with every "usual" filled in.</summary>
internal sealed class SignContext
{
    private const string UsualModule = "led-7512-0.72";

    private readonly double tallest;
    private readonly IReadOnlyList<double> heights;

    public SignContext(SignSpec spec, SignArtwork artwork, PriceBook prices)
    {
        (Spec, Artwork, Prices) = (spec, artwork, prices);
        heights = artwork.Glyphs.Select(glyph => glyph.HeightMm).Distinct().ToList();
        tallest = heights.DefaultIfEmpty().Max();
        Sides = spec.Construction.ReturnMaterialId is { } id ? ReturnStock.Find(id, prices) : null;
        Module = spec.Construction.Lighting == Lighting.None ? null : FindModule();
        DepthMm = DepthFor(tallest);
        PitchMm = Module is null ? 0 : PitchFor(DepthMm, Module);
    }

    public SignSpec Spec { get; }
    public SignArtwork Artwork { get; }
    public PriceBook Prices { get; }
    public ReturnStock? Sides { get; }

    /// <summary>Null when the sign has no light or the price book has no such module.</summary>
    public LedModule? Module { get; }

    public LedRules Rules { get; } = new();
    public double DepthMm { get; }
    public double PitchMm { get; }
    public double TallestLetterMm => tallest;
    public SignConstruction Construction => Spec.Construction;

    public ModuleFit Fit => FitOf(Module!);

    /// <summary>The same for another module.</summary>
    public ModuleFit FitOf(LedModule module) => FitOf(module, DepthMm);

    /// <summary>
    /// The modules to lay once letters of one height are drawn at a scale while other lines stay as they are,
    /// which is what the shop does when told to. A drawing is scaled whole. Deeper sides spread modules out.
    /// </summary>
    public ModuleFit FitAt(double letterHeightMm, double scale)
    {
        var tallestThen = Spec.Artwork is not null ? tallest * scale
            : heights.Max(height => Math.Abs(height - letterHeightMm) < 0.01 ? height * scale : height);
        return FitOf(Module!, DepthFor(tallestThen));
    }

    /// <summary>A scale rounded up so that the line or drawing becomes whole centimeters high.</summary>
    public double RoundedScale(PieceGroup piece, double scale)
    {
        var height = Spec.Artwork is null ? piece.HeightMm : Artwork.HeightMm;
        return Math.Ceiling(scale * height / 10 - 1e-6) * 10 / height;
    }

    /// <summary>"chữ phải cao từ 300 mm", or how large a drawing has to be made for its small shapes to work.</summary>
    public string TallEnough(IEnumerable<(PieceGroup Piece, double HeightMm)> needed)
    {
        var all = needed.ToList();
        if (Spec.Artwork is null)
            return $"chữ phải cao từ {PartNames.Mm(all.Max(need => need.HeightMm))} mm";
        var scale = all.Max(need => need.HeightMm / need.Piece.HeightMm);
        return $"cả hình phải cao từ {PartNames.Mm(Math.Ceiling(scale * Artwork.HeightMm / 10 - 1e-6) * 10)} mm";
    }

    /// <summary>
    /// The color to buy for a layer. The one chosen is for what people see: the front, or the acrylic behind a
    /// panel that has no color to choose. Any other layer of such a sheet stays without a color and so never
    /// shares a sheet with it.
    /// </summary>
    public string ColorOf(LayerRole role, string materialId)
    {
        var isSeen = role is LayerRole.Face or LayerRole.Panel
            || (role == LayerRole.Diffuser && !Construction.Layers.Any(layer =>
                layer.Role == LayerRole.Panel && SheetColors.IsAny(Prices.Material(layer.MaterialId))));
        return isSeen && SheetColors.IsAny(Prices.Material(materialId)) ? SheetColors.Key(Spec.FaceColor) : "";
    }

    private ModuleFit FitOf(LedModule module, double depth) =>
        LedPlanner.FitFor(module, PitchFor(depth, module), Sides?.ThicknessMm ?? 0, Rules);

    private double DepthFor(double tallestLetter)
    {
        if (Spec.ReturnDepthMm > 0)
            return Spec.ReturnDepthMm;
        if (Sides is not null)
            return ReturnDepths.For(tallestLetter, Sides.Heights);
        return Construction.IsPanel && Construction.Lighting != Lighting.None ? ReturnDepths.PanelBoxMm : 0;
    }

    private double PitchFor(double depth, LedModule module) => Spec.LedPitchMm > 0
        ? Math.Max(Spec.LedPitchMm, Rules.SmallestPitchFor(module))
        : Rules.PitchFor(depth, module);

    private LedModule? FindModule() => Spec.LedModuleId is { } id
        ? Prices.LedModules.FirstOrDefault(module => module.Id == id)
        : Prices.LedModules.FirstOrDefault(module => module.Id == UsualModule) ?? Prices.LedModules.FirstOrDefault();
}
