using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Which font file draws a line of text. Collections (.ttc) hold several faces.</summary>
public sealed record FontChoice(string Family, string Style, string FilePath, int FaceIndex = 0);

/// <summary>One line of lettering. Height is the height of a plain capital such as H, without its marks.</summary>
public sealed record SignLine
{
    public string Text { get; init; } = "";
    public FontChoice? Font { get; init; }
    public double CapHeightMm { get; init; } = 300;

    /// <summary>Extra space between letters; negative closes them up.</summary>
    public double LetterSpacingMm { get; init; }

    /// <summary>From the bottom of this line's capitals to the top of the next line's.</summary>
    public double GapBelowMm { get; init; } = 100;

    public TextAlign Align { get; init; } = TextAlign.Center;
}

/// <summary>One letter, or one drawn shape of a logo, where it stands on the sign.</summary>
public sealed record SignGlyph
{
    /// <summary>The character as typed, or a name such as "Hình 1" for artwork.</summary>
    public required string Text { get; init; }

    /// <summary>0-based line of text; artwork is line 0.</summary>
    public int Line { get; init; }

    /// <summary>In sign coordinates: X from the left of the sign, Y up from its lowest point.</summary>
    public required Region Shape { get; init; }

    /// <summary>The line's cap height, or the shape's own height for artwork.</summary>
    public required double HeightMm { get; init; }
}

/// <summary>Everything drawn on the sign, in sign coordinates.</summary>
public sealed record SignArtwork(IReadOnlyList<SignGlyph> Glyphs)
{
    public Region Outline => Region.UnionAll(Glyphs.Select(glyph => glyph.Shape));
    public double WidthMm => Glyphs.Count == 0 ? 0 : Glyphs.Max(g => g.Shape.MaxX) - Glyphs.Min(g => g.Shape.MinX);
    public double HeightMm => Glyphs.Count == 0 ? 0 : Glyphs.Max(g => g.Shape.MaxY) - Glyphs.Min(g => g.Shape.MinY);
}

/// <summary>What a flat layer of a letter is for.</summary>
public enum LayerRole
{
    /// <summary>The front people see.</summary>
    Face,

    /// <summary>The metal ring around an acrylic face, open in the middle.</summary>
    Rim,

    /// <summary>Closes the back and carries the LEDs.</summary>
    Back,

    /// <summary>The thick core a flat letter is glued to.</summary>
    Core,

    /// <summary>A background panel the letters are cut out of.</summary>
    Panel,

    /// <summary>Acrylic behind a cut-out panel that lets the light through.</summary>
    Diffuser,
}

/// <summary>One sheet layer of a sign's construction.</summary>
public sealed record SignLayer
{
    public required LayerRole Role { get; init; }
    public required string MaterialId { get; init; }

    /// <summary>
    /// Added to the letter's outline all round, in millimeters: negative for a part that sits inside
    /// the sides, positive for one that overlaps behind a panel.
    /// </summary>
    public double OffsetMm { get; init; }

    /// <summary>For a <see cref="LayerRole.Rim"/>: how wide the ring is.</summary>
    public double RimWidthMm { get; init; }

    /// <summary>True when the part is cut face down, so the drawing is mirrored.</summary>
    public bool Mirrored { get; init; }
}

public enum Lighting
{
    None,

    /// <summary>Light through the face.</summary>
    Front,

    /// <summary>Light thrown back onto the wall ("hắt chân").</summary>
    Halo,
}

/// <summary>
/// How one kind of sign is built. Shops change it, so it is data: a saved order keeps its own copy and
/// does not move when the shop edits its defaults.
/// </summary>
public sealed record SignConstruction
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>One sentence on what it is and when to choose it.</summary>
    public string Description { get; init; } = "";

    public IReadOnlyList<SignLayer> Layers { get; init; } = [];

    /// <summary>The <see cref="Pricing.ReturnMaterial.Id"/> of the sides, or null for a flat letter.</summary>
    public string? ReturnMaterialId { get; init; }

    public Lighting Lighting { get; init; }

    /// <summary>Distance from the wall for <see cref="Lighting.Halo"/>.</summary>
    public double StandoffMm { get; init; }

    /// <summary>True when the letters are cut out of one panel instead of standing alone.</summary>
    public bool IsPanel { get; init; }

    /// <summary>Strokes narrower than this cannot be built; zero when there is no such limit.</summary>
    public double MinimumStrokeMm { get; init; }
}

/// <summary>The whole request for one sign: what the shop types in and what an order saves.</summary>
public sealed record SignSpec
{
    public string Name { get; init; } = "";
    public IReadOnlyList<SignLine> Lines { get; init; } = [];

    /// <summary>Set instead of <see cref="Lines"/> when the sign comes from a drawing file.</summary>
    public ArtworkFile? Artwork { get; init; }

    public required SignConstruction Construction { get; init; }

    /// <summary>The color the customer asked for, such as "đỏ"; empty when the material says enough.</summary>
    public string FaceColor { get; init; } = "";

    /// <summary>Height of the sides. Zero asks for the usual height for this letter size.</summary>
    public double ReturnDepthMm { get; init; }

    /// <summary>The background panel; null when the letters go straight on the wall.</summary>
    public PanelSpec? Panel { get; init; }

    public string? LedModuleId { get; init; }

    /// <summary>Spacing between LED modules. Zero asks for the usual spacing at this depth.</summary>
    public double LedPitchMm { get; init; }

    public string? PowerSupplyId { get; init; }

    public int Quantity { get; init; } = 1;
}

/// <summary>A drawing already turned into shapes, scaled to its real size. Paths are kept so the order opens without the file.</summary>
public sealed record ArtworkFile(string FileName, IReadOnlyList<PathsD> Shapes, double HeightMm);

/// <summary>A flat panel behind, or around, the letters.</summary>
public sealed record PanelSpec(double WidthMm, double HeightMm, string MaterialId);

public enum NoticeLevel
{
    /// <summary>Good to know.</summary>
    Info,

    /// <summary>Can be made, but look at it first.</summary>
    Warning,

    /// <summary>Cannot be made as asked.</summary>
    Problem,
}

/// <summary>Something the shop should know, in Vietnamese, with what to do about it.</summary>
public sealed record Notice(NoticeLevel Level, string Text)
{
    /// <summary>The letters it is about, as indexes into <see cref="SignArtwork.Glyphs"/>.</summary>
    public IReadOnlyList<int> Glyphs { get; init; } = [];
}

/// <summary>One closed side wall, cut flat as a strip and bent round the letter.</summary>
public sealed record ReturnStrip
{
    /// <summary>"Thành chữ A, vòng ngoài".</summary>
    public required string Name { get; init; }
    public required int Glyph { get; init; }
    public required double LengthMm { get; init; }
    public required double HeightMm { get; init; }

    /// <summary>
    /// How much of the length, at its end, laps over the start of the wall or of the wall's next length. Zero
    /// where the ends meet.
    /// </summary>
    public double JoinMm { get; init; }

    /// <summary>Distances from the strip's start where it bends, with the angle in degrees (positive bends left).</summary>
    public IReadOnlyList<StripBend> Bends { get; init; } = [];
}

public sealed record StripBend(double AtMm, double Degrees);

/// <summary>One LED module: its center and the direction of its long side.</summary>
public sealed record LedPosition(double X, double Y, double Radians, int Glyph)
{
    /// <summary>The run of wire it is on, from 1. Positions come in the order they are wired.</summary>
    public int Run { get; init; }
}

/// <summary>Modules, power and wiring for a whole sign.</summary>
public sealed record LedLayout
{
    public required string ModuleId { get; init; }
    public required double PitchMm { get; init; }
    public IReadOnlyList<LedPosition> Positions { get; init; } = [];
    public double Watts { get; init; }

    /// <summary>Load with the reserve the shop keeps.</summary>
    public double DesignWatts { get; init; }

    /// <summary>Power supply ids with how many of each.</summary>
    public IReadOnlyList<(string PowerSupplyId, int Count)> PowerSupplies { get; init; } = [];

    /// <summary>Separate runs of wire, none longer than the module allows.</summary>
    public int RunCount { get; init; }
}

/// <summary>Everything worked out for one sign, before it is laid on sheets. Lengths are for one copy of the sign.</summary>
public sealed record SignBuild
{
    public required SignSpec Spec { get; init; }
    public required SignArtwork Artwork { get; init; }
    public required double ReturnDepthMm { get; init; }
    public IReadOnlyList<CutPart> Parts { get; init; } = [];
    public IReadOnlyList<ReturnStrip> Returns { get; init; } = [];
    public LedLayout? Leds { get; init; }

    /// <summary>Stroke widths and the smallest workable height of every letter, in the artwork's order.</summary>
    public IReadOnlyList<LetterAnalysis> Letters { get; init; } = [];

    public IReadOnlyList<Notice> Notices { get; init; } = [];
    public double ReturnLengthMm => Returns.Sum(strip => strip.LengthMm);
    public bool CanBuild => Notices.All(notice => notice.Level != NoticeLevel.Problem);
}
