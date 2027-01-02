using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>Opens the files customers send and turns them into clean shapes in millimeters.</summary>
public static class DrawingImporter
{
    private const string RedoHint = "Mở bằng phần mềm đã vẽ rồi lưu lại DXF bản 2000 hoặc 2004.";

    // Deeply nested files make the PDF and CAD libraries call themselves over and over.
    private const int ReaderStack = 64 * 1024 * 1024;
    private const int DeepestBrackets = 200;

    /// <summary>For the file dialog: every kind that can be read.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".dxf", ".dwg", ".svg", ".pdf", ".ai"];

    private enum FileKind
    {
        Dxf,
        Dwg,
        Svg,
        Pdf,
    }

    /// <summary>Reads one file. A bad one comes back with <see cref="ImportedDrawing.Failed"/> and why.</summary>
    /// <exception cref="OperationCanceledException">The caller canceled.</exception>
    public static ImportedDrawing Import(string path, ImportSettings? settings = null,
        CancellationToken cancel = default)
    {
        settings ??= new ImportSettings();
        var name = Path.GetFileName(path);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(settings.Limits.MaxTime);
            return WithinTime(() => Read(path, name, settings, limit.Token), settings.Limits.MaxTime, limit.Token);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            return Failure(name, "Đọc file quá lâu nên đã dừng. Xóa bớt phần không cắt rồi lưu lại.");
        }
        catch (ImportStoppedException stopped)
        {
            return Failure(name, stopped.Message);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return Failure(name, $"File hỏng hoặc lưu kiểu lạ, không đọc được. {RedoHint}");
        }
    }

    /// <summary>Reads several files at once, keeping their order. One bad file does not stop the rest.</summary>
    public static IReadOnlyList<ImportedDrawing> ImportMany(IReadOnlyList<string> paths,
        ImportSettings? settings = null, IProgress<int>? done = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var drawings = new ImportedDrawing[paths.Count];
        var count = 0;
        var options = new ParallelOptions
        {
            CancellationToken = cancel,
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount - 1, 1, 4),
        };
        Parallel.For(0, paths.Count, options, i =>
        {
            drawings[i] = Import(paths[i], settings, cancel);
            done?.Report(Interlocked.Increment(ref count));
        });
        return drawings;
    }

    private static ImportedDrawing Failure(string name, string text) => new()
    {
        FileName = name,
        Failed = true,
        Notices = [new Notice(NoticeLevel.Problem, text)],
    };

    // A library that hangs on a broken file cannot be stopped, but it can be left behind.
    private static ImportedDrawing WithinTime(Func<ImportedDrawing> read, TimeSpan time, CancellationToken cancel)
    {
        ImportedDrawing? result = null;
        ExceptionDispatchInfo? error = null;
        using var finished = new ManualResetEventSlim();
        var reader = new Thread(() =>
        {
            try
            {
                result = read();
            }
            catch (Exception caught)
            {
                error = ExceptionDispatchInfo.Capture(caught);
            }
            try
            {
                finished.Set();
            }
            catch (ObjectDisposedException)
            {
                // Nobody is waiting any more.
            }
        }, ReaderStack)
        {
            IsBackground = true,
            Name = "Import",
        };
        reader.Start();
        finished.Wait(cancel);
        error?.Throw();
        return result!;
    }

    private static ImportedDrawing Read(string path, string name, ImportSettings settings, CancellationToken cancel)
    {
        // Numbers in messages keep their decimal point on a Vietnamese Windows.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var file = Open(path);
        if (file.Length == 0)
            throw new ImportStoppedException("File rỗng. Xin khách gửi lại.");
        if (file.Length > settings.Limits.MaxFileBytes)
            throw new ImportStoppedException(
                $"File nặng {file.Length / 1048576.0:0} MB, "
                + $"quá giới hạn {settings.Limits.MaxFileBytes / 1048576.0:0} MB. "
                + "Xóa ảnh và phần không cắt rồi lưu lại.");

        var drawing = new RawDrawing(settings, cancel);
        var kind = KindOf(file, name);
        file.Position = 0;
        switch (kind)
        {
            case FileKind.Dxf or FileKind.Dwg:
                CadFileReader.Read(file, kind == FileKind.Dwg, drawing);
                break;
            case FileKind.Svg:
                SvgFileReader.Read(file, drawing);
                break;
            case FileKind.Pdf:
                RejectDeepBrackets(file);
                PdfFileReader.Read(file, drawing);
                break;
        }
        cancel.ThrowIfCancellationRequested();
        return Build(name, drawing, cancel);
    }

    // Shared, so that a drawing still open in CAD can be read.
    private static FileStream Open(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ImportStoppedException(File.Exists(path)
                ? "Không mở được file. Đóng chương trình đang dùng file này rồi thử lại."
                : "Không tìm thấy file. Chọn lại file.", error);
        }
    }

    /// <summary>Goes by what is in the file: customers rename files and mail programs cut off endings.</summary>
    private static FileKind KindOf(FileStream file, string name)
    {
        var start = new byte[4096];
        var length = file.ReadAtLeast(start, start.Length, false);
        var text = Encoding.Latin1.GetString(start, 0, length);
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (text.Contains("%PDF-"))
            return FileKind.Pdf;
        if (text.StartsWith("AC10"))
            return FileKind.Dwg;
        if (extension == ".cdr"
            || text.StartsWith("RIFF") && text.IndexOf("CDR", StringComparison.Ordinal) is > 0 and < 12)
            throw new ImportStoppedException("File CorelDRAW (.cdr) không đọc thẳng được. Trong Corel bấm Ctrl+A, "
                + "Ctrl+Q để chuyển chữ thành đường cong, rồi xuất DXF, SVG hoặc PDF.");
        if (text.Contains("%!PS") || extension == ".eps")
            throw new ImportStoppedException("File EPS hoặc AI đời cũ không đọc được. Mở bằng Corel hoặc Illustrator, "
                + "chuyển chữ thành đường cong, rồi xuất DXF, SVG hoặc PDF.");
        if (IsPicture(start))
            throw new ImportStoppedException("Đây là ảnh, không phải bản vẽ nét nên không cắt được. "
                + "Xin khách file DXF, SVG, PDF, AI hoặc vẽ lại theo ảnh.");
        if (text.Contains("<svg") || extension == ".svg")
            return FileKind.Svg;
        if (extension == ".dxf" || text.StartsWith("AutoCAD Binary DXF") || text.Contains("SECTION"))
            return FileKind.Dxf;
        throw new ImportStoppedException(
            $"Không đọc được loại file này (\"{extension}\"). Xin khách file DXF, DWG, SVG, PDF hoặc AI.");
    }

    private static bool IsPicture(byte[] start) =>
        start is [0x89, (byte)'P', (byte)'N', (byte)'G', ..] or [0xFF, 0xD8, 0xFF, ..]
            or [(byte)'G', (byte)'I', (byte)'F', ..] or [(byte)'B', (byte)'M', ..]
            or [(byte)'I', (byte)'I', 42, 0, ..] or [(byte)'M', (byte)'M', 0, 42, ..]
            or [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..];

    private static void RejectDeepBrackets(FileStream file)
    {
        var buffer = new byte[81920];
        var run = 0;
        int read;
        while ((read = file.Read(buffer)) > 0)
        {
            foreach (var value in buffer.AsSpan(0, read))
            {
                if (value is (byte)'[' or (byte)'<')
                    run++;
                else if (value is not (9 or 10 or 13 or 32))
                    run = 0;
                if (run > DeepestBrackets)
                    throw new ImportStoppedException("File PDF hỏng. Xuất lại PDF, hoặc xuất DXF.");
            }
        }
        file.Position = 0;
    }

    private static ImportedDrawing Build(string name, RawDrawing drawing, CancellationToken cancel)
    {
        if (drawing.Paths.Count == 0)
            return Failure(name, NothingFound(name, drawing)) with { PageCount = drawing.PageCount };

        var keys = drawing.Paths.Select(FileDoctor.GroupKey).Distinct().ToList();
        var numbers = keys.Select((key, i) => (key, i)).ToDictionary(pair => pair.key, pair => pair.i);
        var members = drawing.Paths.ToLookup(path => numbers[FileDoctor.GroupKey(path)]);
        var uses = Uses(drawing.Settings, keys, members);

        var cuts = drawing.Paths.Select(path => (Path: path, Group: numbers[FileDoctor.GroupKey(path)]))
            .Where(pair => uses[pair.Group] == PathUse.Cut).ToList();
        var result = FileDoctor.Examine(cuts, keys, drawing.Settings, cancel);
        var marks = Marks(drawing.Paths.Where(path => uses[numbers[FileDoctor.GroupKey(path)]] == PathUse.Engrave));
        var bounds = Geo.Bounds(result.Loops.Select(loop => loop.Points)
            .Concat(result.OpenPaths.Select(open => open.Points)).Concat(marks.Select(mark => mark.Points)));
        var units = UnitGuesser.Guess(drawing, cuts.Select(pair => pair.Path).ToList());

        var size = UnitGuesser.ToNotice(units, bounds, drawing.SizeIsStated);

        var groups = keys.Select((key, i) => ToGroup(key, members[i].ToList(), uses[i], result, i, keys, cancel))
            .ToList();
        var reading = ReadingNotes(drawing, groups, members, numbers);
        return new ImportedDrawing
        {
            FileName = name,
            Shapes = groups,
            Pieces = WithMarks(result.Pieces, marks),
            OpenPaths = result.OpenPaths,
            Marks = marks,
            Before = cuts.Select(pair => pair.Path).ToList(),
            Units = units,
            BoundsMm = bounds,
            PageCount = drawing.PageCount,
            Issues = size == null
                ? result.Issues
                : [new FileIssue(IssueKind.WrongSize, size.Level, size.Text), .. result.Issues],
            CutLengthBeforeMm = result.CutLengthBeforeMm,
            CutLengthAfterMm = result.CutLengthAfterMm,
            DuplicateLengthMm = result.DuplicateLengthMm,
            ReadingNotes = reading,
            Notices = Notices(reading, result, size),
        };
    }

    private static string NothingFound(string name, RawDrawing drawing)
    {
        if (Path.GetExtension(name).Equals(".ai", StringComparison.OrdinalIgnoreCase) && drawing.Texts.Count > 0)
            return "File AI này lưu không kèm nội dung PDF. Trong Illustrator lưu lại và tích "
                + "\"Create PDF Compatible File\", hoặc xuất DXF, SVG.";
        if (drawing.Images > 0)
            return "Trong file chỉ có ảnh, không có nét vẽ nên không cắt được. "
                + "Xin khách file vẽ gốc hoặc vẽ lại theo ảnh.";
        if (drawing.Texts.Count > 0)
            return "Trong file chỉ có chữ chưa chuyển thành đường cong. Trong Corel bấm Ctrl+Q, "
                + "Illustrator bấm Ctrl+Shift+O, rồi lưu lại.";
        if (drawing.CountedNotices().FirstOrDefault(note => note.Level == NoticeLevel.Warning) is { } left)
            return $"Không có nét nào để cắt. {left.Text}";
        return drawing.PageCount > 1
            ? $"Trang {drawing.Settings.Page} không có nét nào. File có {drawing.PageCount} trang, chọn trang khác."
            : $"File không có nét nào để cắt. {RedoHint}";
    }

    private static List<PathUse> Uses(ImportSettings settings, List<string> keys, ILookup<int, DrawnPath> members)
    {
        var uses = keys.Select((_, i) => members[i].First())
            .Select(path => LayerUses.Of(path.Layer, path.IsDashed)).ToList();

        // A name or line style that would leave nothing to cut has been misread.
        if (!uses.Contains(PathUse.Cut))
            uses = uses.Select(_ => PathUse.Cut).ToList();
        for (var i = 0; i < keys.Count; i++)
        {
            if (settings.Uses.TryGetValue(keys[i], out var chosen))
                uses[i] = chosen;
        }
        return uses;
    }

    private static List<MarkPath> Marks(IEnumerable<DrawnPath> paths)
    {
        var marks = new List<MarkPath>();
        var seen = new HashSet<string>();
        foreach (var path in paths)
        {
            var bounds = Geo.Bounds([path.Points]);
            var length = Geo.PathLength(path.Points, path.Closed);
            if (length > 1e-3 && seen.Add(
                $"{bounds.left:0.00} {bounds.top:0.00} {bounds.right:0.00} {bounds.bottom:0.00} {length:0.00}"))
                marks.Add(new MarkPath(path.Points, path.Closed));
        }
        return marks;
    }

    private static IReadOnlyList<ImportedPiece> WithMarks(IReadOnlyList<ImportedPiece> pieces, List<MarkPath> marks)
    {
        if (marks.Count == 0)
            return pieces;
        var own = marks.ToLookup(mark => HolderOf(mark, pieces));
        return pieces.Select((piece, i) => own.Contains(i) ? piece with { Marks = own[i].ToList() } : piece).ToList();
    }

    // Most of a mark's points decide, so one that reaches past the edge still belongs.
    private static int HolderOf(MarkPath mark, IReadOnlyList<ImportedPiece> pieces)
    {
        var step = Math.Max(1, mark.Points.Count / 8);
        var probes = mark.Points.Where((_, i) => i % step == 0)
            .Append(Geo.Middle(mark.Points[0], mark.Points[^1])).ToList();
        for (var i = 0; i < pieces.Count; i++)
        {
            var shape = pieces[i].Shape;
            if (probes.Count(p => p.x >= shape.MinX && p.x <= shape.MaxX && p.y >= shape.MinY && p.y <= shape.MaxY
                    && shape.Contains(p.x, p.y)) * 2 > probes.Count)
                return i;
        }
        return -1;
    }

    private static ShapeGroup ToGroup(string key, List<DrawnPath> paths, PathUse use, DoctorResult result, int number,
        List<string> keys, CancellationToken cancel)
    {
        var group = new ShapeGroup
        {
            Key = key,
            Layer = paths[0].Layer,
            Color = paths[0].Color,
            IsDashed = paths[0].IsDashed,
            Use = use,
        };
        if (use != PathUse.Cut)
            return group with { LengthMm = paths.Sum(path => Geo.PathLength(path.Points, path.Closed)) };
        var loops = result.Loops.Where(loop => loop.Group == number).ToList();
        return group with
        {
            Shapes = Nesting.Pieces(loops, keys, cancel).Select(piece => piece.Shape).ToList(),
            LengthMm = loops.Sum(loop => loop.Length)
                + result.OpenPaths.Where(open => open.Group == key).Sum(open => Geo.PathLength(open.Points, false)),
        };
    }

    /// <summary>What of the file is not among the shapes, or was understood in a way the shop should check.</summary>
    private static List<Notice> ReadingNotes(RawDrawing drawing, List<ShapeGroup> groups,
        ILookup<int, DrawnPath> members, Dictionary<string, int> numbers)
    {
        var notes = new List<Notice>([.. drawing.Notices, .. drawing.CountedNotices()]);
        foreach (var group in groups.Where(group => group.Use != PathUse.Cut))
        {
            if (group.Use == PathUse.Engrave)
            {
                notes.Add(new Notice(NoticeLevel.Info, $"\"{group.Key}\" được hiểu là nét khắc, không cắt đứt."));
                continue;
            }

            // A layer called "tấm" or "khung" may well hold the outline of the part itself.
            var closed = group.IsDashed || drawing.Settings.Uses.ContainsKey(group.Key)
                ? 0
                : members[numbers[group.Key]].Count(path => path.Closed);
            notes.Add(closed == 0
                ? new Notice(NoticeLevel.Info, $"\"{group.Key}\" được hiểu là nét chỉ dẫn, không cắt.")
                : new Notice(NoticeLevel.Warning, $"Lớp \"{group.Key}\" có {closed} hình kín nhưng tên giống lớp "
                    + "chỉ dẫn nên không cắt. Nếu phải cắt thì chọn Cắt đứt cho lớp này ở Soi file."));
        }
        if (drawing.PageCount > 1)
        {
            var isChosen = drawing.Settings.Page > 1;
            notes.Add(new Notice(isChosen ? NoticeLevel.Info : NoticeLevel.Warning, $"File có {drawing.PageCount} "
                + $"trang, đang lấy trang {drawing.Settings.Page}, các trang khác chưa có trong báo giá."));
        }
        return notes;
    }

    private static List<Notice> Notices(List<Notice> reading, DoctorResult result, Notice? size)
    {
        var notices = new List<Notice>();
        if (size != null)
            notices.Add(size);
        notices.AddRange(reading);
        AddIssueSummary(notices, result);
        return notices;
    }

    private static void AddIssueSummary(List<Notice> notices, DoctorResult result)
    {
        if (result.DuplicateLengthMm > 0.5)
            notices.Add(new Notice(NoticeLevel.Info,
                $"Đã bỏ nét trùng: tổng nét cắt từ {result.CutLengthBeforeMm / 1000:0.00} m còn "
                + $"{result.CutLengthAfterMm / 1000:0.00} m."));
        var joined = result.Issues.Count(issue => issue is { Kind: IssueKind.Gap, Fixed: true });
        if (joined > 0)
            notices.Add(new Notice(NoticeLevel.Info, $"Đã nối {joined} nét hở nhỏ."));
        var gaps = result.Issues.Count(issue => issue is { Kind: IssueKind.Gap, Fixed: false });
        if (gaps > 0)
            notices.Add(new Notice(NoticeLevel.Problem, $"Còn {gaps} chỗ nét hở phải sửa trong file vẽ."));
        if (result.Pieces.Count == 0)
            notices.Add(new Notice(NoticeLevel.Problem, "Không có hình kín nào để cắt."));
    }
}
