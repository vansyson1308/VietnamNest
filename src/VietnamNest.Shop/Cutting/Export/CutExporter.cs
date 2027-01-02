using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Sheets that go to one machine.</summary>
public sealed record SheetExport(IReadOnlyList<CutSheet> Sheets, MachineFormat Format, ExportSettings Settings);

/// <summary>Writes layouts to machine files: a file per sheet, or a file per piece.</summary>
public static class CutExporter
{
    /// <summary>The note left beside machine files nobody has cut from yet.</summary>
    public const string NoteFileName = "DOC TRUOC KHI CAT.txt";

    private const double TouchingMm = 0.001;

    // Without accents: machine software reads files in many alphabets.
    private const string NoteInFile = "CHUA THU TREN MAY THAT - CAT THU 1 CHI TIET TRUOC";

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
        return Save([Render(PagesOf(sheets, settings), format, settings)], folder, settings.Overwrite);
    }

    /// <summary>
    /// Writes the sheets of several machines to one folder: every file, or none when anything is wrong.
    /// Each needs a <see cref="ExportSettings.FileCode"/> of its own.
    /// </summary>
    public static ExportResult ExportAll(IReadOnlyList<SheetExport> jobs, string folder, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return Save(jobs.Select(job => Render(PagesOf(job.Sheets, job.Settings), job.Format, job.Settings)).ToList(),
            folder, overwrite);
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
        return Save([Render(pages, format, settings)], folder, settings.Overwrite);
    }

    private static List<CutPage> PagesOf(IReadOnlyList<CutSheet> sheets, ExportSettings settings)
    {
        var ownNumbers = sheets.Select(sheet => sheet.Number).Distinct().Count() == sheets.Count;
        return sheets.Where(sheet => sheet.Parts.Count > 0).Select((sheet, i) =>
        {
            var number = ownNumbers ? sheet.Number : i + 1;
            return CutPage.OfSheet(FileNames.Numbered(settings.FileCode, 'T', number),
                $"Tấm {number}: {sheet.Stock.Name}", sheet, settings.LongSideAlongY);
        }).ToList();
    }

    /// <summary>The files as text, by name, with what to tell the worker.</summary>
    private sealed record Rendering(IReadOnlyList<(string Name, string Title, string Text)> Files,
        IReadOnlyList<Notice> Notices)
    {
        public bool IsUntested { get; init; }
    }

    private static Rendering Render(List<CutPage> pages, MachineFormat format, ExportSettings settings)
    {
        if (pages.Count == 0)
            return new Rendering([], []);
        if (pages.Find(page => LayoutCheck.SmallestGap(page.Sheet, TouchingMm) < TouchingMm) is { } overlapping)
        {
            return new Rendering([], [new Notice(NoticeLevel.Problem,
                $"{overlapping.Title}: có chi tiết chồng nhau. Xếp lại tấm này trước khi xuất.")]);
        }
        var rendered = pages.SelectMany(page => format.Render(page, settings).Select(file => (
            Name: page.FileName + file.Suffix + format.Extension,
            Title: file.Suffix.Length == 0 ? page.Title : $"{page.Title} (khắc dấu)",
            File: file))).ToList();
        var notices = rendered.SelectMany(item => item.File.Notices).ToList();
        if (!format.FieldTested)
        {
            notices.Insert(0, new Notice(NoticeLevel.Info,
                $"{format.Name}: chưa thử trên máy thật. Xem lại hình trong phần mềm máy rồi cắt thử một chi tiết."));
        }
        notices.Add(new Notice(NoticeLevel.Info, format.Instructions));
        return new Rendering(rendered.Select(item => (item.Name, item.Title, format.FieldTested
            ? item.File.Text
            : format.WithNote(item.File.Text, NoteInFile))).ToList(), notices)
        {
            IsUntested = !format.FieldTested,
        };
    }

    private static ExportResult Save(IReadOnlyList<Rendering> renderings, string folder, bool overwrite)
    {
        var notices = renderings.SelectMany(rendering => rendering.Notices).DistinctBy(notice => notice.Text).ToList();
        if (notices.Any(notice => notice.Level == NoticeLevel.Problem))
            return Failed(notices.Where(notice => notice.Level != NoticeLevel.Info).ToList());
        var files = renderings.SelectMany(rendering => rendering.Files).ToList();
        if (files.Count == 0)
            return Failed([new Notice(NoticeLevel.Problem, "Chưa có chi tiết nào để xuất. Xếp tấm trước.")]);
        var existing = files.Select(file => file.Name).Where(name => File.Exists(Path.Combine(folder, name))).ToList();
        if (existing.Count > 0 && !overwrite)
            return Failed([Existing(existing)]) with { ExistingFiles = existing };
        var placed = files.Select(file => file with { Name = Path.Combine(folder, file.Name) }).ToList();
        try
        {
            Directory.CreateDirectory(folder);
            if (renderings.Any(rendering => rendering.IsUntested))
                AtomicFiles.Write([(Path.Combine(folder, NoteFileName), NoteFor(notices))], overwrite: true);
            AtomicFiles.Write(placed.Select(file => (file.Name, file.Text)).ToList(), overwrite);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException)
        {
            return Failed([new Notice(NoticeLevel.Problem, $"Không ghi được file vào \"{folder}\". Kiểm tra USB còn "
                + "chỗ, thư mục cho phép ghi và file không đang mở ở phần mềm khác.")]);
        }
        return new ExportResult(placed.Select(file => new ExportedFile(file.Name, file.Title)).ToList(), notices);
    }

    private static string NoteFor(List<Notice> notices) => string.Join("\r\n",
    [
        "Các file cắt VietnamNest ghi trong thư mục này CHƯA THỬ TRÊN MÁY THẬT.",
        "Cắt thử 1 chi tiết trên tấm bỏ, đo lại, đạt rồi mới cắt cả tấm.",
        "",
        .. notices.Select(notice => $"- {notice.Text}"),
        "",
    ]);

    private static Notice Existing(List<string> names) => new(NoticeLevel.Problem,
        $"Thư mục đã có {string.Join(", ", names.Take(3))}"
        + (names.Count > 3 ? $" và {names.Count - 3} file khác. " : ". ")
        + "Chọn ghi đè hoặc thư mục khác.");

    private static ExportResult Failed(IReadOnlyList<Notice> notices) => new([], notices);
}
