using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>A drawing the machine's own software turns into motion. Sizes are finished sizes, without kerf.</summary>
internal abstract class DrawingFormat : MachineFormat
{
    protected abstract string Write(CutDrawing drawing);

    /// <summary>What to look at in this software for this drawing.</summary>
    protected virtual IEnumerable<Notice> Look(CutDrawing drawing) => [];

    // 999 is the comment of a DXF file; drawing programs commonly sign their files with one at the top.
    internal override string WithNote(string text, string note) => $"999\r\n{note}\r\n{text}";

    internal sealed override IReadOnlyList<RenderedFile> Render(CutPage page, ExportSettings settings)
    {
        var drawing = CutDrawing.Of(page, settings);
        return [new RenderedFile("", Write(drawing), Look(drawing).ToList())];
    }
}

internal sealed class AcrylicLaserDxf : DrawingFormat
{
    public override string Id => "dxf-laser-mica";
    public override string Name => "DXF laser mica";
    public override string Description => "Laser CO2 dùng RDWorks (Ruida), LaserCAD hoặc LightBurn.";
    public override string Extension => ".dxf";
    public override string Instructions =>
        "Khi mở file chọn đơn vị mm. Nét đỏ là cắt đứt, nét xanh dương là khắc. "
        + "Kích thước là cỡ thật, bù mạch cắt đặt trong phần mềm máy.";

    protected override string Write(CutDrawing drawing) => Dxf2000.Write(drawing);
}

internal sealed class MetalLaserDxf : DrawingFormat
{
    private const double EasilyDroppedMm = 3;

    public override string Id => "dxf-laser-kim-loai";
    public override string Name => "DXF laser kim loại";
    public override string Description => "Laser fiber dùng CypCut, HypCut, Weihong V15 hoặc Raytools XC3000.";
    public override string Extension => ".dxf";
    public override string Instructions =>
        "Trong CypCut gán lớp KHAC vào lớp 15 (khắc trước), lớp CAT vào lớp cắt của vật liệu. "
        + "File không có đường vào dao và chưa bù mạch cắt: để CypCut thêm, đừng bù hai lần.";

    protected override string Write(CutDrawing drawing) => Dxf2000.Write(drawing);

    protected override IEnumerable<Notice> Look(CutDrawing drawing)
    {
        var small = drawing.Paths.Count(path => path.Use == PathUse.Cut && SizeOf(path.Shape) < EasilyDroppedMm);
        if (small > 0)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Có {small} đường cắt nhỏ hơn {EasilyDroppedMm} mm (dấu, chấm, lỗ nhỏ). CypCut có thể tự xóa khi mở "
                + "file: tắt mục xóa hình nhỏ rồi đếm lại.");
        }
    }

    private static double SizeOf(FittedPath path) => path.Circle is { } circle
        ? 2 * circle.Radius
        : Math.Max(path.Vertices.Max(v => v.X) - path.Vertices.Min(v => v.X),
            path.Vertices.Max(v => v.Y) - path.Vertices.Min(v => v.Y));
}

internal sealed class LightBurnSvg : DrawingFormat
{
    public override string Id => "svg-lightburn";
    public override string Name => "SVG LightBurn";
    public override string Description => "Laser điều khiển bằng LightBurn.";
    public override string Extension => ".svg";
    public override string Instructions =>
        "Lớp 02 (đỏ) là cắt đứt, lớp 01 (xanh dương) là khắc. Mở xong đo lại một cạnh để chắc đúng cỡ mm.";

    protected override string Write(CutDrawing drawing) => SvgText.Write(drawing);

    internal override string WithNote(string text, string note)
    {
        var afterTag = text.IndexOf('>', text.IndexOf("<svg", StringComparison.Ordinal)) + 1;
        return text.Insert(afterTag, $"\n<!-- {note} -->");
    }
}

internal sealed class OldPolylineDxf : DrawingFormat
{
    public override string Id => "dxf-r12";
    public override string Name => "DXF R12 nét liền";
    public override string Description => "Aspire, ArtCAM, máy bẻ chữ và phần mềm cũ đọc được POLYLINE.";
    public override string Extension => ".dxf";
    public override string Instructions =>
        "File R12 không ghi đơn vị: khi mở chọn mm. Lớp CAT là cắt đứt, KHAC là khắc.";

    protected override string Write(CutDrawing drawing) => DxfR12.Write(drawing, separateLines: false);
}

internal sealed class OldLineDxf : DrawingFormat
{
    public override string Id => "dxf-r12-net-roi";
    public override string Name => "DXF R12 nét rời";
    public override string Description =>
        "NcStudio đọc thẳng DXF và phần mềm không nhận POLYLINE. Chỉ có đoạn thẳng, cung và đường tròn.";
    public override string Extension => ".dxf";
    public override string Instructions =>
        "File R12 không ghi đơn vị: khi mở chọn mm. Mở xong dùng lệnh nối nét nếu phần mềm cần đường kín.";

    protected override string Write(CutDrawing drawing) => DxfR12.Write(drawing, separateLines: true);
}
