using System.Globalization;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>
/// A program a router runs as it is. The bit's radius is already in the path, so the machine must not
/// add its own.
/// </summary>
internal abstract class RouterFormat : MachineFormat
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public sealed override bool NeedsRouterSettings => true;

    /// <summary>What this controller must be set to.</summary>
    protected abstract string ControllerNote { get; }

    public sealed override string Instructions =>
        "Đường dao đã bù bán kính dao: tắt bù dao trên máy. Đặt gốc X Y ở góc dưới trái tấm. "
        + ControllerNote + " Chạy không tải phía trên tấm trước khi cắt.";

    internal sealed override IReadOnlyList<RenderedFile> Render(CutPage page, ExportSettings settings)
    {
        if (settings.Router is not { } router)
            return [Refused(new Notice(NoticeLevel.Problem, "Nhập dao, độ dày tấm và gốc Z trước khi xuất G-code."))];
        var problems = router.Problems().ToList();
        if (problems.Count == 0 && TooClose(page.Sheet, router.ToolDiameterMm))
        {
            problems.Add(new Notice(NoticeLevel.Problem, $"{page.Title}: khe giữa các chi tiết nhỏ hơn dao "
                + $"{Text(router.ToolDiameterMm)} mm, cắt sẽ phạm vào chi tiết bên cạnh. Xếp lại với khe ít nhất "
                + $"{Text(router.ToolDiameterMm)} mm hoặc đổi dao nhỏ hơn."));
        }
        if (problems.Count > 0)
            return [Refused([.. problems])];
        var files = new List<RenderedFile>();
        var hasMarks = settings.IncludeMarks && router.Marks != RouterMarks.Skip
            && page.Sheet.Parts.Any(part => part.Part.Marks.Count > 0);
        if (hasMarks && router.Marks == RouterMarks.OwnFile)
            files.Add(RenderMarks(page, router));
        files.Add(RenderCuts(page, router, hasMarks && router.Marks == RouterMarks.SameFile));
        return files;
    }

    private static RenderedFile Refused(params Notice[] problems) => new("", "", problems);

    private static bool TooClose(CutSheet sheet, double toolDiameter) =>
        LayoutCheck.SmallestGap(sheet, toolDiameter) < toolDiameter - LayoutCheck.Tolerance;

    private static RenderedFile RenderMarks(CutPage page, RouterSettings router)
    {
        var program = new RouterProgram(router);
        AddMarks(program, page);
        return Finish("K", program, page, router, []);
    }

    private static RenderedFile RenderCuts(CutPage page, RouterSettings router, bool withMarks)
    {
        var program = new RouterProgram(router);
        if (withMarks)
            AddMarks(program, page);
        var paths = page.Sheet.Parts.Select(part => part.Part).Distinct<CutPart>(ReferenceEqualityComparer.Instance)
            .ToDictionary<CutPart, CutPart, ToolPaths>(part => part, part => new ToolPaths(part, router.ToolDiameterMm),
                ReferenceEqualityComparer.Instance);
        var loose = new List<CutPart>();
        foreach (var ring in CutOrder.Of(page.Sheet.Parts, router.ToolDiameterMm / 2))
        {
            foreach (var path in paths[ring.Part.Part].For(ring.Index))
            {
                // Outer paths turn left and hole paths right, which is conventional for a right-hand bit.
                var placed = path.Select(ring.Part.Place);
                var isOutside = !ring.IsHole && Clipper.Area(path) > 0;
                var hasTabs = program.CutThrough(new PathD(router.Climb ? placed.Reverse() : placed), isOutside);
                if (isOutside && !hasTabs)
                    loose.Add(ring.Part.Part);
            }
        }
        return Finish("", program, page, router, Limits(paths, router).Concat(WithoutTabs(loose, router)));
    }

    private static IEnumerable<Notice> WithoutTabs(List<CutPart> loose, RouterSettings router)
    {
        if (router.TabsPerPart <= 0 || loose.Count == 0)
            yield break;
        var names = loose.GroupBy(part => part.Name).Select(same => $"{same.Key} ({same.Count()})");
        yield return new Notice(NoticeLevel.Warning,
            $"Chi tiết quá nhỏ, không có mấu giữ: {Listed(names)}. Dán băng keo hai mặt xuống bàn trước khi cắt.");
    }

    private static void AddMarks(RouterProgram program, CutPage page)
    {
        foreach (var part in page.Sheet.Parts)
        {
            foreach (var mark in part.Part.Marks)
                program.Mark(mark.Points.Select(part.Place).ToList(), mark.Closed);
        }
    }

    private static RenderedFile Finish(string suffix, RouterProgram program, CutPage page, RouterSettings router,
        IEnumerable<Notice> notices)
    {
        var (tableX, tableY) = (router.TableXMm ?? page.Width, router.TableYMm ?? page.Height);
        var reach = program.Reach;
        if (program.IsEmpty)
        {
            return Refused(new Notice(NoticeLevel.Problem,
                $"{page.Title}: dao {Text(router.ToolDiameterMm)} mm không cắt được đường nào. Đổi dao nhỏ hơn."));
        }
        if (reach.left < 0 || reach.top < 0 || reach.right > tableX || reach.bottom > tableY)
        {
            var turned = reach.left >= 0 && reach.top >= 0 && reach.right <= tableY && reach.bottom <= tableX;
            return Refused(new Notice(NoticeLevel.Problem, $"{page.Title}: dao chạy từ X{Text(reach.left)} "
                + $"Y{Text(reach.top)} đến X{Text(reach.right)} Y{Text(reach.bottom)}, ra ngoài khổ {Text(tableX)} × "
                + $"{Text(tableY)} mm. "
                + (turned ? "Đổi chiều dài tấm sang trục Y." : "Dùng tấm lớn hơn, tăng chừa mép hoặc đổi máy.")));
        }
        return new RenderedFile(suffix, program.Finish(), notices.ToList());
    }

    private static IEnumerable<Notice> Limits(Dictionary<CutPart, ToolPaths> paths, RouterSettings router)
    {
        var tool = Text(router.ToolDiameterMm);
        if (Names(path => path.HolesTooSmall) is { } holes)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Lỗ nhỏ hơn dao {tool} mm nên không cắt: {holes}. Đổi dao nhỏ hơn hoặc khoan sau.");
        }
        if (Names(path => path.ClosedSlots) is { } slots)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Khe hẹp hơn dao {tool} mm nên bị liền: {slots}. Đổi dao nhỏ hơn hoặc nới khe.");
        }
        if (Names(path => path.RoundedCorners) is { } corners)
        {
            yield return new Notice(NoticeLevel.Info,
                $"Góc trong bị bo theo dao {tool} mm: {corners}. Cần góc vuông thì dũa tay.");
        }

        string? Names(Func<ToolPaths, int> count)
        {
            var found = paths.Where(pair => count(pair.Value) > 0)
                .Select(pair => $"{pair.Key.Name} ({count(pair.Value)})").ToList();
            return found.Count == 0 ? null : Listed(found);
        }
    }

    private static string Listed(IEnumerable<string> names)
    {
        var all = names.ToList();
        return string.Join(", ", all.Take(5)) + (all.Count > 5 ? $" và {all.Count - 5} chi tiết khác" : "");
    }

    private static string Text(double value) => value.ToString("0.###", Invariant);
}

internal sealed class NcStudioGcode : RouterFormat
{
    public override string Id => "gcode-ncstudio";
    public override string Name => "G-code NcStudio";
    public override string Description => "CNC router dùng NcStudio (Weihong).";
    public override string Extension => ".nc";
    protected override string ControllerNote =>
        "Kiểm tra chiều trục Z trong NcStudio: số dương phải là nhấc dao lên.";
}

internal sealed class RichAutoGcode : RouterFormat
{
    public override string Id => "gcode-richauto";
    public override string Name => "G-code RichAuto";
    public override string Description => "CNC router dùng tay cầm DSP RichAuto A11, A15, A18.";
    public override string Extension => ".nc";
    protected override string ControllerNote =>
        "Nếu tay cầm đang để bỏ qua F hoặc S thì máy chạy theo tốc độ đặt trên tay cầm, không theo file.";
}

internal sealed class Mach3Gcode : RouterFormat
{
    public override string Id => "gcode-mach3";
    public override string Name => "G-code Mach3";
    public override string Description => "CNC router dùng Mach3.";
    public override string Extension => ".nc";
    protected override string ControllerNote => "Mach3 phải đang để đơn vị mm.";
}
