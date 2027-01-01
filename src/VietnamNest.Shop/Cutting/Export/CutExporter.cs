using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Writes layouts to machine files: a file per sheet, or a file per piece.</summary>
public static class CutExporter
{
    private const double TouchingMm = 0.001;

    /// <summary>
    /// One file per sheet ("D12T01.dxf"). Sheets are numbered by <see cref="CutSheet.Number"/>, or in the
    /// order given when two share a number.
    /// </summary>
    public static ExportResult ExportSheets(IReadOnlyList<CutSheet> sheets, MachineFormat format,
        ExportSettings settings, string folder)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(settings);
        var ownNumbers = sheets.Select(sheet => sheet.Number).Distinct().Count() == sheets.Count;
        var pages = sheets.Where(sheet => sheet.Parts.Count > 0).Select((sheet, i) =>
        {
            var number = ownNumbers ? sheet.Number : i + 1;
            return CutPage.OfSheet(FileNames.Numbered(settings.FileCode, 'T', number),
                $"Tấm {number}: {sheet.Stock.Name}", sheet, settings.LongSideAlongY);
        }).ToList();
        return Export(pages, format, settings, folder);
    }

    /// <summary>One file per kind of piece ("D12C01.dxf"), for bending machines or cutting a piece again.</summary>
    public static ExportResult ExportParts(IReadOnlyList<CutPart> parts, MachineFormat format, ExportSettings settings,
        string folder)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(settings);
        var margin = format.NeedsRouterSettings ? settings.Router?.ToolDiameterMm ?? 0 : 0;
        var pages = parts.Where(part => !part.Shape.IsEmpty)
            .Select((part, i) => CutPage.OfPart(FileNames.Numbered(settings.FileCode, 'C', i + 1), part, margin))
            .ToList();
        return Export(pages, format, settings, folder);
    }

    private static ExportResult Export(List<CutPage> pages, MachineFormat format, ExportSettings settings,
        string folder)
    {
        if (pages.Count == 0)
            return Failed([new Notice(NoticeLevel.Problem, "Chưa có chi tiết nào để xuất. Xếp tấm trước.")]);
        if (pages.Find(page => LayoutCheck.SmallestGap(page.Sheet, TouchingMm) < TouchingMm) is { } overlapping)
        {
            return Failed([new Notice(NoticeLevel.Problem,
                $"{overlapping.Title}: có chi tiết chồng nhau. Xếp lại tấm này trước khi xuất.")]);
        }
        var rendered = pages.SelectMany(page => format.Render(page, settings).Select(file => (
            Path: Path.Combine(folder, page.FileName + file.Suffix + format.Extension),
            Title: file.Suffix.Length == 0 ? page.Title : $"{page.Title} (khắc dấu)",
            File: file))).ToList();
        var notices = rendered.SelectMany(item => item.File.Notices).DistinctBy(notice => notice.Text).ToList();
        if (notices.Any(notice => notice.Level == NoticeLevel.Problem))
            return Failed(notices);
        var existing = rendered.Where(item => File.Exists(item.Path))
            .Select(item => Path.GetFileName(item.Path)).ToList();
        if (existing.Count > 0 && !settings.Overwrite)
            return Failed([Existing(existing)]) with { ExistingFiles = existing };
        if (!format.FieldTested)
        {
            notices.Insert(0, new Notice(NoticeLevel.Info,
                $"{format.Name}: chưa thử trên máy thật. Xem lại hình trong phần mềm máy rồi cắt thử một chi tiết."));
        }
        notices.Add(new Notice(NoticeLevel.Info, format.Instructions));
        return Save(rendered.Select(item => (item.Path, item.Title, item.File.Text)).ToList(), notices, settings,
            folder);
    }

    private static ExportResult Save(List<(string Path, string Title, string Text)> files, List<Notice> notices,
        ExportSettings settings, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            AtomicFiles.Write(files.Select(file => (file.Path, file.Text)).ToList(), settings.Overwrite);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException)
        {
            return Failed([new Notice(NoticeLevel.Problem, $"Không ghi được file vào \"{folder}\". Kiểm tra USB còn "
                + "chỗ, thư mục cho phép ghi và file không đang mở ở phần mềm khác.")]);
        }
        return new ExportResult(files.Select(file => new ExportedFile(file.Path, file.Title)).ToList(), notices);
    }

    private static Notice Existing(List<string> names) => new(NoticeLevel.Problem,
        $"Thư mục đã có {string.Join(", ", names.Take(3))}"
        + (names.Count > 3 ? $" và {names.Count - 3} file khác. " : ". ")
        + "Chọn ghi đè hoặc thư mục khác.");

    private static ExportResult Failed(IReadOnlyList<Notice> notices) => new([], notices);
}
