using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Says what will go wrong in the shop and what to do about it.</summary>
internal sealed class SignNotices(SignContext context)
{
    // A CNC router commonly cuts thin sheet with a 3 mm bit; a laser gets into anything wider than its beam.
    private const double UsualBitMm = 3;
    private const double NarrowestWebMm = 5;
    private const double SmallestLoosePieceMm = 15;
    private const double LongSignMm = 4000;

    public static Notice About(PieceGroup group, NoticeLevel level, string text) => new(level, text)
    {
        Glyphs = group.Uses.Select(use => use.Glyph).Distinct().Order().ToList(),
    };

    public IEnumerable<Notice> ForPiece(PieceReading reading)
    {
        if (reading.Modules is { } modules && modules.DarkPoints.Count > 0)
            yield return ForDarkPiece(reading, modules);
        else if (reading.IsTooNarrow)
            yield return ForNarrowStroke(reading);
        else if (reading.Modules is { IsTight: true })
            yield return ForTightModules(reading);
        var group = reading.Group;
        var (width, height) = (group.Shape.Width, group.Shape.Height);
        if (Math.Max(width, height) < SmallestLoosePieceMm)
        {
            yield return About(group, NoticeLevel.Warning,
                $"{PartNames.OfPiece(group)} chỉ {PartNames.Mm(width)} × {PartNames.Mm(height)} mm, "
                + "dễ rơi mất khi cắt. Chừa cầu nối hoặc cắt dư vài cái.");
        }
        if (!context.Construction.IsPanel && NarrowSpots.FindGap(group.Shape, UsualBitMm) is { } gap)
        {
            var needed = Math.Ceiling(group.HeightMm * UsualBitMm / gap / 10) * 10;
            yield return About(group, NoticeLevel.Warning,
                $"{PartNames.OfPiece(group)} có khe chỉ rộng {PartNames.Mm(gap)} mm, dao 3 mm không lọt. "
                + $"Cắt bằng laser, hoặc chữ phải cao từ {PartNames.Mm(needed)} mm.");
        }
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
        if (NarrowSpots.FindGap(outline, NarrowestWebMm) is { } web)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Có chỗ tấm nền giữa hai nét chữ chỉ còn {PartNames.Mm(web)} mm, dễ cong gãy. "
                + "Giãn chữ ra hoặc làm chữ to hơn.");
        }
    }

    private Notice ForDarkPiece(PieceReading reading, ModulePlacement modules)
    {
        var group = reading.Group;
        var name = PartNames.OfPiece(group);
        var stroke = PartNames.Mm(reading.Map.TypicalStroke);
        var module = context.Module!;
        var size = $"{PartNames.Mm(module.LengthMm)} × {PartNames.Mm(module.WidthMm)} mm";
        var fitsAcross = 2 * reading.Map.Field.Deepest >= context.FitAt(1).NarrowestStroke;
        var trouble = (modules.Modules.Count, fitsAcross) switch
        {
            (0, false) => $"{name} chỉ rộng {stroke} mm, không đặt được LED.",
            (0, true) => $"{name} rộng {stroke} mm nhưng module {size} không nằm lọt.",
            _ => $"{name} có chỗ module {size} không vào được, sẽ tối hơn chỗ khác.",
        };
        var choices = new List<string>();
        if (reading.SmallestHeightMm is { } height)
            choices.Add($"chữ phải cao từ {PartNames.Mm(height)} mm");
        if (fitsAcross)
            choices.Add("dùng module ngắn hơn");
        choices.Add(group.First.IsBody ? "chọn kiểu chữ không đèn" : "cắt dấu đặc không đèn");
        var isHopeless = group.First.IsBody && modules.Modules.Count == 0;
        return About(group, isHopeless ? NoticeLevel.Problem : NoticeLevel.Warning,
            $"{trouble} {PartNames.Capitalize(string.Join(", hoặc ", choices))}.");
    }

    private Notice ForNarrowStroke(PieceReading reading)
    {
        var least = PartNames.Mm(context.Construction.MinimumStrokeMm);
        var (trouble, otherwise) = context.Sides is null
            ? ("dễ gãy khi cắt và dán", "chọn phông chữ đậm hơn")
            : ("khó uốn thành", "chọn kiểu chữ không có thành");
        var stroke = PartNames.Mm(reading.NarrowestStrokeMm);
        // A letter with a few fine ends can still be made with care; one drawn in thin lines cannot.
        var isThinAllOver = reading.Map.TypicalStroke < context.Construction.MinimumStrokeMm;
        var level = reading.Group.First.IsBody && isThinAllOver ? NoticeLevel.Problem : NoticeLevel.Warning;
        var height = PartNames.Mm(reading.StrokeHeightMm);
        return About(reading.Group, level,
            $"{PartNames.OfPiece(reading.Group)} có nét chỉ rộng {stroke} mm, "
            + $"{trouble} (cần từ {least} mm). Chữ phải cao từ {height} mm, hoặc {otherwise}.");
    }

    private Notice ForTightModules(PieceReading reading) => About(reading.Group, NoticeLevel.Info,
        $"{PartNames.OfPiece(reading.Group)} hẹp, có module LED nằm cách thành dưới "
        + $"{PartNames.Mm(context.Rules.EdgeClearanceMm)} mm. Dán đúng theo dấu khắc trên đáy.");
}
