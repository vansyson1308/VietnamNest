using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Signs;

/// <summary>What the shop asked for, with every "usual" filled in.</summary>
internal sealed class SignContext
{
    private const string UsualModule = "led-7512-0.72";

    private readonly double tallest;

    public SignContext(SignSpec spec, SignArtwork artwork, PriceBook prices)
    {
        (Spec, Artwork, Prices) = (spec, artwork, prices);
        tallest = artwork.Glyphs.Select(glyph => glyph.HeightMm).DefaultIfEmpty().Max();
        Sides = spec.Construction.ReturnMaterialId is { } id ? ReturnStock.Find(id, prices) : null;
        Module = spec.Construction.Lighting == Lighting.None ? null : FindModule();
        DepthMm = DepthAt(1);
        PitchMm = PitchAt(1);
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

    /// <summary>The modules to lay when the whole sign is drawn at a scale: deeper sides spread them out.</summary>
    public ModuleFit FitAt(double scale) =>
        LedPlanner.FitFor(Module!, PitchAt(scale), Sides?.ThicknessMm ?? 0, Rules);

    private double DepthAt(double scale)
    {
        if (Spec.ReturnDepthMm > 0)
            return Spec.ReturnDepthMm;
        if (Sides is not null)
            return ReturnDepths.For(tallest * scale, Sides.Heights);
        return Construction.IsPanel && Construction.Lighting != Lighting.None ? ReturnDepths.PanelBoxMm : 0;
    }

    private double PitchAt(double scale)
    {
        if (Module is null)
            return 0;
        return Spec.LedPitchMm > 0
            ? Math.Max(Spec.LedPitchMm, Rules.SmallestPitchFor(Module))
            : Rules.PitchFor(DepthAt(scale), Module);
    }

    private LedModule? FindModule() => Spec.LedModuleId is { } id
        ? Prices.LedModules.FirstOrDefault(module => module.Id == id)
        : Prices.LedModules.FirstOrDefault(module => module.Id == UsualModule) ?? Prices.LedModules.FirstOrDefault();
}
