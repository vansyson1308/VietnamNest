using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Says what will go wrong in the shop and what to do about it.</summary>
internal sealed class SignNotices(SignContext context)
{
    // A CNC router commonly cuts thin sheet with a 3 mm bit; a laser gets into anything wider than its beam.
    private const double UsualBitMm = 3;
    private const double NarrowestWebMm = 5;

    // The gap is told to 0.1 mm, so the height worked out from it can fall a little short.
    private const double GapStepMm = 0.1;
    private static readonly double[] RoomTried = [1, 1.1, 1.25];
    private const double SmallestLoosePieceMm = 15;
    private const double LongSignMm = 4000;
    private const int MostPairsListed = 3;

    // Research 1, 4: acrylic faces wider than this are made from 5 mm, or they sag and drum.
    private const double WidestThinAcrylicMm = 1000;
    private const double ThickAcrylicMm = 5;

    // Research 1, 4: how thick painted steel is up to a letter height.
    private static readonly (double UpTo, double Thickness)[] SteelFaces =
        [(325, 1), (650, 1.2), (double.MaxValue, 1.5)];

    // Modules with one or two LEDs are sold from about 20 mm long.
    private static readonly double[] ShorterLengths = [60, 50, 40, 30, 20];

    /// <summary>
    /// One sentence about several pieces that have the same trouble. With more than one line of text it says
    /// which line, since the same letter may be fine in another.
    /// </summary>
    public static Notice About(SignContext context, IEnumerable<PieceReading> readings, NoticeLevel level, string text)
    {
        var glyphs = readings.SelectMany(reading => reading.Group.Uses).Select(use => use.Glyph).Distinct().Order()
            .ToList();
        var lines = glyphs.Select(glyph => context.Artwork.Glyphs[glyph].Line).Distinct().ToList();
        var named = HasLines(context) && lines is [var line]
            ? $"Dòng {line + 1}: {char.ToLowerInvariant(text[0])}{text[1..]}"
            : text;
        return new Notice(level, named) { Glyphs = glyphs };
    }

    private static bool HasLines(SignContext context) =>
        context.Artwork.Glyphs.Select(glyph => glyph.Line).Distinct().Skip(1).Any();

    // Lines of different heights need different heights, so each gets its own sentence.
    private int LineOf(PieceReading reading) =>
        HasLines(context) ? context.Artwork.Glyphs[reading.Group.First.Glyph].Line : 0;

    public IEnumerable<Notice> ForPieces(IReadOnlyList<PieceReading> readings)
    {
        var dark = readings.Where(IsDark).ToList();
        // Told of where modules do not fit either, unless the height asked for then widens the strokes as well.
        var narrow = readings.Where(reading => reading.IsTooNarrow)
            .Where(reading => !IsDark(reading) || HasModules(reading) || reading.SmallestHeightMm is null).ToList();
        var tight = readings.Except(dark).Except(narrow)
            .Where(reading => reading.Modules is { IsTight: true }).ToList();
        foreach (var same in dark.GroupBy(reading =>
            (HasModules(reading), reading.Group.First.IsBody, reading.IsTooNarrow,
                reading.SmallestHeightMm is null, LineOf(reading))))
            yield return ForDarkPieces([.. same], readings);
        foreach (var same in narrow.GroupBy(reading =>
            (reading.Group.First.IsBody, IsThinAllOver(reading), LineOf(reading))))
            yield return ForNarrowStrokes([.. same]);
        if (tight.Count > 0)
            yield return ForTightModules(tight);
        var dim = readings.Except(dark).Where(reading => reading.Modules is { DimTips.Count: > 0 }).ToList();
        if (dim.Count > 0)
            yield return ForDimTips(dim);
        var small = readings.Where(reading => SizeOf(reading) < SmallestLoosePieceMm).ToList();
        if (small.Count > 0)
            yield return ForSmallPieces(small);
        foreach (var gaps in context.Construction.IsPanel ? [] : ForNarrowGaps(readings))
            yield return gaps;
    }

    /// <summary>
    /// Letters that run into each other cannot be built one by one; cut out of a panel they become one hole.
    /// </summary>
    public IEnumerable<Notice> ForTouchingLetters(Func<IReadOnlyList<SignLine>, SignArtwork>? redraw)
    {
        if (context.Spec.Artwork is not null)
        {
            if (LetterClearance.FindTouching(context.Artwork.Glyphs) is { Count: > 0 } shapes)
                yield return ForTouching(shapes, "Gộp lại hoặc tách ra trong phần mềm vẽ rồi nhập lại file.");
            yield break;
        }
        var spread = new LetterSpread(context.Spec.Lines, context.Artwork, redraw,
            context.Construction.IsPanel ? CutOutPanel.SeamedLettersApartMm : LetterClearance.LeastMm);
        if (spread.InLine.Count > 0)
        {
            yield return ForTouching(spread.InLine, "Bấm Chỉnh kỹ hơn, đặt Giãn giữa các chữ từ "
                + $"{PartNames.Mm(spread.SpacingMm)} mm, hoặc chọn phông khác.{ForJoinedScript(spread.InLine)}");
        }
        if (spread.AcrossLines.Count > 0)
            yield return ForCloseLines(spread);
    }

    private Notice ForCloseLines(LetterSpread spread)
    {
        var advice = $"Bấm Chỉnh kỹ hơn, đặt Cách dòng dưới từ {PartNames.Mm(spread.GapMm)} mm.";
        if (!context.Construction.IsPanel)
            return ForTouching(spread.AcrossLines, advice);
        var apart = spread.AcrossLines.Select(pair => (Pair: pair, Mm: DistanceBetween(pair))).ToList();
        var touching = apart.Where(close => close.Mm < LetterClearance.LeastMm).Select(close => close.Pair).ToList();
        return touching.Count > 0
            ? ForTouching(touching, advice)
            : ForNarrowRim(spread.AcrossLines, CutOutPanel.GluedRimMm(apart.Min(close => close.Mm)), advice);
    }

    private double DistanceBetween(TouchingLetters pair) => NarrowSpots.FindDistance(
        context.Artwork.Glyphs[pair.First].Shape, context.Artwork.Glyphs[pair.Second].Shape,
        CutOutPanel.SeamedLettersApartMm) ?? CutOutPanel.SeamedLettersApartMm;

    // The sheets of acrylic behind two lines meet halfway between the letters.
    private static Notice ForNarrowRim(IReadOnlyList<TouchingLetters> close, double rim, string advice) =>
        new(NoticeLevel.Warning,
            $"Hai dòng chữ gần nhau, mép mica độn để dán chỗ hẹp nhất chỉ còn {PartNames.Mm(rim)} mm. {advice}")
        {
            Glyphs = LettersOf(close),
        };

    private static List<int> LettersOf(IReadOnlyList<TouchingLetters> pairs) =>
        pairs.SelectMany(pair => new[] { pair.First, pair.Second }).Distinct().Order().ToList();

    // Where most neighbors touch, the font is one that writes them joined.
    private string ForJoinedScript(IReadOnlyList<TouchingLetters> touching)
    {
        if (2 * touching.Count < context.Artwork.Glyphs.Count - 1)
            return "";
        return context.Construction.IsPanel
            ? " Kiểu chữ viết liền thì để nguyên cũng được."
            : " Kiểu chữ viết liền thì nối nét trong phần mềm vẽ rồi nhập file.";
    }

    private Notice ForTouching(IReadOnlyList<TouchingLetters> touching, string advice)
    {
        var names = touching.Select(pair => PartNames.Letters(
            new[] { pair.First, pair.Second }.Select(glyph => context.Artwork.Glyphs[glyph].Text))).Distinct().ToList();
        var listed = string.Join("; ", names.Take(MostPairsListed));
        var more = names.Count > MostPairsListed ? $" và {names.Count - MostPairsListed} cặp khác" : "";
        var (level, trouble) = context.Construction.IsPanel
            ? (NoticeLevel.Warning, "lỗ khoét dính liền nhau, khó đọc")
            : (NoticeLevel.Problem, "không làm rời từng chữ được");
        return new Notice(level,
            $"{PartNames.Capitalize(listed)}{more} sát hoặc chồng lên nhau, {trouble}. {advice}")
        {
            Glyphs = LettersOf(touching),
        };
    }

    public IEnumerable<Notice> ForSides()
    {
        if (context.Sides is not { Heights.Count: > 0 } sides)
            yield break;
        if (!sides.Heights.Any(height => Math.Abs(height - context.DepthMm) < 0.01))
        {
            var sold = string.Join(", ", sides.Heights.Select(PartNames.Mm));
            yield return new Notice(NoticeLevel.Warning,
                $"{sides.Name} không có bản cao {PartNames.Mm(context.DepthMm)} mm. Các bản có bán: {sold} mm.");
        }
        var usual = ReturnDepths.For(context.TallestLetterMm, []);
        if (context.Spec.ReturnDepthMm <= 0 && usual >= 1.25 * sides.Heights[^1])
        {
            yield return new Notice(NoticeLevel.Info,
                $"Chữ cao {PartNames.Mm(context.TallestLetterMm)} mm thường làm thành khoảng {PartNames.Mm(usual)} mm, "
                + $"nhưng {PartNames.Capitalize(sides.Name)} chỉ cao tới {PartNames.Mm(sides.Heights[^1])} mm. "
                + "Muốn thành cao hơn thì chọn kiểu có thành cắt từ tấm.");
        }
    }

    /// <summary>A large letter needs a thicker front than the usual one.</summary>
    public IEnumerable<Notice> ForThinFaces()
    {
        var layer = context.Construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Face);
        if (context.Sides is null || layer is null || context.Prices.Material(layer.MaterialId) is not { } used)
            yield break;
        var glyphs = context.Artwork.Glyphs;
        var large = Enumerable.Range(0, glyphs.Count)
            .Where(i => used.ThicknessMm < ThicknessFor(used.Family, glyphs[i]) - 0.01).ToList();
        if (large.Count == 0)
            yield break;
        var needed = large.Max(i => ThicknessFor(used.Family, glyphs[i]));
        var better = context.Prices.Materials.Where(other => other.Family == used.Family && other.Color == used.Color
            && other.ThicknessMm >= needed - 0.01).MinBy(other => other.ThicknessMm);
        var advice = better is null ? $"Dùng tấm dày từ {PartNames.Mm(needed)} mm" : $"Chọn {better.Name}";
        yield return new Notice(NoticeLevel.Warning,
            $"{PartNames.Capitalize(PartNames.Letters(large.Select(i => glyphs[i].Text)))} lớn, mặt "
            + $"{PartNames.Mm(used.ThicknessMm)} mm dễ võng và rung. {advice}.")
        { Glyphs = large };
    }

    private static double ThicknessFor(MaterialFamily family, SignGlyph glyph) => family switch
    {
        MaterialFamily.Acrylic => Math.Min(glyph.Shape.Width, glyph.Shape.Height) > WidestThinAcrylicMm
            ? ThickAcrylicMm : 0,
        MaterialFamily.Galvanized or MaterialFamily.Steel =>
            SteelFaces.First(face => glyph.HeightMm <= face.UpTo).Thickness,
        _ => 0,
    };

    public IEnumerable<Notice> ForLeds(LedLayout? leds)
    {
        if (context.Construction.Lighting == Lighting.None)
            yield break;
        if (leds is null)
        {
            yield return new Notice(NoticeLevel.Problem, context.Spec.LedModuleId is { } id
                ? $"Bảng giá không có module LED \"{id}\". Chọn module khác hoặc thêm vào bảng giá."
                : "Bảng giá chưa có module LED nào. Thêm module vào bảng giá rồi tính lại.");
            yield break;
        }
        if (context.Spec.LedPitchMm > 0 && context.Spec.LedPitchMm < leds.PitchMm)
        {
            yield return new Notice(NoticeLevel.Info,
                $"Bước LED {PartNames.Mm(context.Spec.LedPitchMm)} mm ngắn hơn module, "
                + $"đã lấy {PartNames.Mm(leds.PitchMm)} mm.");
        }
        if (leds.Positions.Count > 0 && leds.PowerSupplies.Count == 0)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Bảng giá chưa có bộ nguồn nào. Cần nguồn tải được {PartNames.Mm(leds.DesignWatts)} W.");
        }
        if (context.Spec.PowerSupplyId is { } supply && context.Prices.PowerSupplies.All(known => known.Id != supply))
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Bảng giá không có nguồn \"{supply}\", đã chọn bộ nguồn rẻ nhất đủ tải.");
        }
        if (leds.Positions.Count > 0 && context.Artwork.WidthMm > LongSignMm)
            yield return new Notice(NoticeLevel.Info, "Biển dài hơn 4 m: cấp điện từ cả hai đầu để LED không tối dần.");
    }

    /// <summary>For letters cut out of a panel: thin strips of panel left between strokes break.</summary>
    public IEnumerable<Notice> ForPanelWebs(Region outline)
    {
        double?[] strips = [NarrowSpots.FindGap(outline, NarrowestWebMm),
            NarrowSpots.FindStripBetween(outline, NarrowestWebMm)];
        if (strips.Min() is { } web)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Có chỗ tấm nền giữa hai nét chữ chỉ còn {PartNames.Mm(web)} mm, dễ cong gãy. "
                + (IsWithinALetter(web) ? "Làm chữ to hơn hoặc đổi font." : "Giãn chữ ra hoặc làm chữ to hơn."));
        }
    }

    // Spacing the letters out does nothing for the notch of an M.
    private bool IsWithinALetter(double web) => context.Artwork.Glyphs
        .Any(glyph => NarrowSpots.FindGap(glyph.Shape, NarrowestWebMm) is { } gap && gap <= web + 0.1);

    /// <summary>The box behind a cut-out panel: letters the rows of modules do not reach.</summary>
    public IEnumerable<Notice> ForDarkBox(LedLayout? leds)
    {
        if (leds is null || BoxLeds.DarkLetters(context, leds) is not { Count: > 0 } dark)
            yield break;
        var letters = PartNames.Letters(dark.Select(glyph => context.Artwork.Glyphs[glyph].Text));
        yield return new Notice(NoticeLevel.Warning,
            $"{PartNames.Capitalize(letters)} có chỗ xa module LED hơn {PartNames.Mm(0.8 * leds.PitchMm)} mm, sẽ tối. "
            + "Giảm bước LED hoặc tăng khổ tấm nền.")
        { Glyphs = dark };
    }

    private static bool IsDark(PieceReading reading) => reading.Modules is { DarkPoints.Count: > 0 };

    private static double SizeOf(PieceReading reading) =>
        Math.Max(reading.Group.Shape.Width, reading.Group.Shape.Height);

    private static bool HasModules(PieceReading reading) => reading.Modules is { Modules.Count: > 0 };

    private Notice ForDarkPieces(List<PieceReading> same, IReadOnlyList<PieceReading> all)
    {
        var isBody = same[0].Group.First.IsBody;
        var choices = new List<string>();
        if (HeightThatLights(same, all) is { } height)
            choices.Add(context.TallEnough([(same[0].Group, height)]));
        if (!same[0].IsTooNarrow && ModuleThatLights(same) is { } module)
            choices.Add(module);
        choices.Add(isBody ? "chọn kiểu chữ không đèn" : "cắt dấu đặc không đèn");
        var isHopeless = isBody && !HasModules(same[0]);
        return About(context, same, isHopeless ? NoticeLevel.Problem : NoticeLevel.Warning,
            $"{LedTrouble(same)} {PartNames.Capitalize(string.Join(", hoặc ", choices))}.");
    }

    // A larger sign gets other rows of modules, so the letters that are fine now are looked at again too. One
    // that stays dark at any height is told of by itself.
    private double? HeightThatLights(List<PieceReading> same, IReadOnlyList<PieceReading> all)
    {
        if (!same.TrueForAll(reading => reading.SmallestHeightMm is not null))
            return null;
        var first = same[0].Group;
        var line = all.Where(reading => LineOf(reading) == LineOf(same[0])
            && (reading.Group.First.IsBody || !first.First.IsBody)
            && (!IsDark(reading) || reading.SmallestHeightMm is not null)).ToList();
        // Where nothing near their own height suits the whole line, the height the worst letter needs may.
        return (CommonScaleFrom(same) ?? CommonScaleFrom(line)) * first.HeightMm;

        double? CommonScaleFrom(List<PieceReading> needed) => PieceReading.CommonLitScale(line,
            needed.Max(reading => reading.SmallestHeightMm / reading.Group.HeightMm) ?? 1,
            scale => context.RoundedScale(first, scale));
    }

    /// <summary>Another module of the price book that lights these pieces, else how short one has to be.</summary>
    private string? ModuleThatLights(List<PieceReading> same)
    {
        var used = context.Module!;
        if (context.Prices.LedModules.FirstOrDefault(other => other.Id != used.Id && Lights(other)) is { } known)
            return $"chọn {known.Name}";
        return ShorterLengths.Where(length => length < used.LengthMm)
            .Where(length => Lights(used with { LengthMm = length })).Select(length => (double?)length).FirstOrDefault()
            is { } longest ? $"dùng module dài không quá {PartNames.Mm(longest)} mm" : null;

        bool Lights(LedModule module) => same.TrueForAll(reading =>
            ModulePlacer.Place(reading.Map, context.FitOf(module)).DarkPoints.Count == 0);
    }

    private string LedTrouble(List<PieceReading> same)
    {
        var name = PartNames.OfPieces(same.Select(reading => reading.Group));
        var size = $"{PartNames.Mm(context.Module!.LengthMm)} × {PartNames.Mm(context.Module.WidthMm)} mm";
        if (HasModules(same[0]))
            return $"{name} có chỗ module {size} không vào được, sẽ tối hơn chỗ khác.";
        if (same.Count > 1)
            return $"{name} quá nhỏ, module LED {size} không nằm lọt.";
        var stroke = PartNames.Mm(same[0].Map.TypicalStroke);
        return FitsAcross(same[0])
            ? $"{name} rộng {stroke} mm nhưng module {size} không nằm lọt."
            : $"{name} chỉ rộng {stroke} mm, không đặt được LED.";
    }

    private bool FitsAcross(PieceReading reading) =>
        2 * reading.Map.Field.Deepest >= context.Fit.NarrowestStroke;

    // A letter with a few fine ends can still be made with care; one drawn in thin lines cannot.
    private bool IsThinAllOver(PieceReading reading) =>
        reading.Map.TypicalStroke < context.Construction.MinimumStrokeMm;

    private Notice ForNarrowStrokes(List<PieceReading> same)
    {
        var least = PartNames.Mm(context.Construction.MinimumStrokeMm);
        var (trouble, otherwise) = context.Sides is null
            ? ("dễ gãy khi cắt và dán", "chọn phông chữ đậm hơn")
            : ("khó uốn thành", "chọn kiểu chữ không có thành");
        var level = same[0].Group.First.IsBody && IsThinAllOver(same[0]) ? NoticeLevel.Problem : NoticeLevel.Warning;
        var height = PartNames.Capitalize(
            context.TallEnough(same.Select(reading => (reading.Group, reading.StrokeHeightMm))));
        return About(context, same, level,
            $"{PartNames.OfPieces(same.Select(reading => reading.Group))} có nét chỉ rộng "
            + $"{Range(same.Select(reading => reading.NarrowestStrokeMm))} mm, {trouble} (cần từ {least} mm). "
            + $"{height}, hoặc {otherwise}.");
    }

    private Notice ForTightModules(List<PieceReading> same) => About(context, same, NoticeLevel.Info,
        $"{PartNames.OfPieces(same.Select(reading => reading.Group))} hẹp, có module LED nằm cách thành dưới "
        + $"{PartNames.Mm(context.Rules.EdgeClearanceMm)} mm. Dán đúng theo dấu khắc trên đáy.");

    private Notice ForDimTips(List<PieceReading> same) => About(context, same, NoticeLevel.Info,
        $"{PartNames.OfPieces(same.Select(reading => reading.Group))} có góc cách module LED hơn "
        + $"{PartNames.Mm(ModuleFit.FurthestShare * context.PitchMm)} mm, sẽ hơi tối. Muốn sáng đều thì giảm bước LED "
        + "hoặc chọn module ngắn hơn.");

    private Notice ForSmallPieces(List<PieceReading> same)
    {
        var smallest = same.MinBy(SizeOf)!.Group.Shape;
        var least = same.Count == 1 ? "chỉ" : "nhỏ nhất";
        return About(context, same, NoticeLevel.Warning,
            $"{PartNames.OfPieces(same.Select(reading => reading.Group))} {least} {PartNames.Mm(smallest.Width)} × "
            + $"{PartNames.Mm(smallest.Height)} mm, dễ rơi mất khi cắt. Chừa cầu nối hoặc cắt dư vài cái.");
    }

    private IEnumerable<Notice> ForNarrowGaps(IReadOnlyList<PieceReading> readings) => readings
        .AsParallel().AsOrdered()
        .Select(reading => (Reading: reading, Gap: NarrowSpots.FindGap(reading.Group.Shape, UsualBitMm)))
        .Where(found => found.Gap is not null)
        .Select(found => new NarrowGap(found.Reading, found.Gap!.Value, HeightThatOpens(found.Reading, found.Gap.Value)))
        .AsSequential().GroupBy(gap => (LineOf(gap.Reading), gap.OpenFromMm is null))
        .Select(same => ForNarrowGaps([.. same]));

    private Notice ForNarrowGaps(List<NarrowGap> gaps)
    {
        var taller = gaps[0].OpenFromMm is null
            ? ""
            : $", hoặc {context.TallEnough(gaps.Select(gap => (gap.Reading.Group, gap.OpenFromMm!.Value)))}";
        return About(context, gaps.Select(gap => gap.Reading), NoticeLevel.Warning,
            $"{PartNames.OfPieces(gaps.Select(gap => gap.Reading.Group))} có khe chỉ rộng "
            + $"{Range(gaps.Select(gap => gap.WidthMm))} mm, dao 3 mm không lọt. Cắt bằng laser{taller}.");
    }

    // The bottom of a sharp V is as tight on a letter of any height: then there is none to advise.
    private static double? HeightThatOpens(PieceReading reading, double gap)
    {
        var height = reading.Group.HeightMm;
        foreach (var room in RoomTried)
        {
            var taller = Math.Ceiling(room * height * UsualBitMm / gap / 10) * 10;
            if (NarrowSpots.FindGap(reading.Group.Shape.Scale(taller / height), UsualBitMm - GapStepMm) is null)
                return taller;
        }
        return null;
    }

    private sealed record NarrowGap(PieceReading Reading, double WidthMm, double? OpenFromMm);

    /// <summary>"12" or "12 đến 14.5".</summary>
    private static string Range(IEnumerable<double> values)
    {
        var sizes = values.ToList();
        var (low, high) = (PartNames.Mm(sizes.Min()), PartNames.Mm(sizes.Max()));
        return low == high ? low : $"{low} đến {high}";
    }
}
