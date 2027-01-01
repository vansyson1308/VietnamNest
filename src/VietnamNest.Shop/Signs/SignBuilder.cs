using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Works out everything a sign is made of, for one copy of it.</summary>
public static class SignBuilder
{
    /// <param name="pieceNames">
    /// For each letter, the names of its loose pieces in the order of <see cref="Region.Pieces"/>; without
    /// them the largest piece is "thân chữ" and the others are numbered.
    /// </param>
    public static SignBuild Build(SignSpec spec, SignArtwork artwork, PriceBook prices,
        IReadOnlyList<IReadOnlyList<string>>? pieceNames = null, SignBuildOptions? options = null)
    {
        var context = new SignContext(spec, artwork, prices);
        options ??= new SignBuildOptions();
        var groups = PieceGroup.Find(artwork, pieceNames, options.CodePrefix);
        if (groups.Count == 0)
            return Nothing(context);
        var readings = PieceReading.ReadAll(groups, context);
        var words = new SignNotices(context);
        var notices = words.ForPieces(readings).ToList();
        var parts = new List<CutPart>();
        var strips = new List<ReturnStrip>();
        LedLayout? leds;
        if (context.Construction.IsPanel)
        {
            parts.AddRange(WithPrefix(CutOutPanel.Cut(context, notices), options.CodePrefix));
            notices.AddRange(words.ForPanelWebs(artwork.Outline));
            leds = PanelLeds(context);
        }
        else
        {
            CutLetters(context, options, readings, parts, strips, notices);
            leds = LetterLeds(context, readings);
        }
        notices.AddRange(words.ForSides());
        notices.AddRange(words.ForLeds(leds));
        return new SignBuild
        {
            Spec = spec,
            Artwork = artwork,
            ReturnDepthMm = context.DepthMm,
            Parts = parts,
            Returns = strips.OrderBy(strip => strip.Glyph).ToList(),
            Leds = leds,
            Letters = LetterAnalyzer.Summarize(artwork, readings),
            Notices = notices.OrderByDescending(notice => notice.Level).ToList(),
        };
    }

    // Panel parts have codes of their own, not ones that start with a letter's number.
    private static IEnumerable<CutPart> WithPrefix(IEnumerable<CutPart> parts, string prefix) =>
        prefix.Length == 0 ? parts : parts.Select(part => part with { Id = $"{prefix}-{part.Id}" });

    /// <summary>The panel a cut-out sign gets while the shop has not given its size.</summary>
    public static PanelSpec UsualPanel(SignArtwork artwork, string materialId) => BackgroundPanel.UsualFor(artwork,
        artwork.Glyphs.Select(glyph => glyph.HeightMm).DefaultIfEmpty().Max(), materialId);

    private static SignBuild Nothing(SignContext context) => new()
    {
        Spec = context.Spec,
        Artwork = context.Artwork,
        ReturnDepthMm = context.DepthMm,
        Notices = [new Notice(NoticeLevel.Problem, "Chưa có chữ hay hình nào. Gõ chữ hoặc nhập file trước.")],
    };

    private static void CutLetters(SignContext context, SignBuildOptions options, PieceReading[] readings,
        List<CutPart> parts, List<ReturnStrip> strips, List<Notice> notices)
    {
        var cutter = new LayerCutter(context, options);
        foreach (var reading in readings)
        {
            parts.AddRange(cutter.Cut(reading));
            if (context.Sides is null)
                continue;
            var (walls, wallParts) = ReturnCutter.Cut(reading.Group, context);
            strips.AddRange(walls);
            parts.AddRange(wallParts);
        }
        notices.AddRange(cutter.Losses());
        if (context.Spec.Panel is { } panel)
            parts.AddRange(WithPrefix(BackgroundPanel.Cut(panel, context, notices), options.CodePrefix));
    }

    private static LedLayout? LetterLeds(SignContext context, PieceReading[] readings)
    {
        if (context.Module is null)
            return null;
        var areas = readings
            .SelectMany(reading => reading.Group.Uses.Select(use => (Use: use, Reading: reading)))
            .OrderBy(piece => piece.Use.Glyph).ThenByDescending(piece => piece.Use.IsBody)
            .Select(piece => new LitArea(piece.Use.Glyph, piece.Reading.Group.Shape, piece.Reading.Modules!,
                piece.Use.X, piece.Use.Y))
            .ToList();
        return LedPlanner.Assemble(areas, context.Module, context.PitchMm, context.Prices.PowerSupplies,
            context.Spec.PowerSupplyId, context.Rules).Layout;
    }

    // The box behind a cut-out panel is open, so modules may reach past the letters to light all of them.
    private static LedLayout? PanelLeds(SignContext context)
    {
        if (context.Module is null)
            return null;
        var glyphs = context.Artwork.Glyphs;
        var areas = Region.UnionAll(glyphs.Select(glyph => glyph.Shape)).Offset(context.Module.LengthMm / 2).Pieces()
            .Select(piece => new LedArea(NearestGlyph(glyphs, piece), piece, -LedPlanner.TightGapMm)).ToList();
        var rules = context.Rules with { EdgeClearanceMm = 0, RowWidthMm = context.PitchMm };
        return LedPlanner.Plan(areas, context.Module, context.PitchMm, context.Prices.PowerSupplies,
            context.Spec.PowerSupplyId, rules).Layout;
    }

    private static int NearestGlyph(IReadOnlyList<SignGlyph> glyphs, Region piece)
    {
        var (x, y) = ((piece.MinX + piece.MaxX) / 2, (piece.MinY + piece.MaxY) / 2);
        return Enumerable.Range(0, glyphs.Count).MinBy(i =>
        {
            var shape = glyphs[i].Shape;
            var (dx, dy) = ((shape.MinX + shape.MaxX) / 2 - x, (shape.MinY + shape.MaxY) / 2 - y);
            return dx * dx + dy * dy;
        });
    }
}
