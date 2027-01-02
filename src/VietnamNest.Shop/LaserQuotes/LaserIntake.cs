using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>A file read and taken apart, ready to go in the table.</summary>
/// <param name="Items">The different pieces, each counted within one drawing. Materials are not set.</param>
public sealed record ReadFile(string FileId, ImportedDrawing Drawing, IReadOnlyList<LaserItem> Items);

/// <summary>Finds the files behind what was dropped and reads them away from the window.</summary>
public static class LaserIntake
{
    private const int MostFiles = 2000;

    /// <summary>
    /// The files to read: folders are looked through for drawings, and anything dropped by itself is kept,
    /// so that a picture or a .cdr gets its own sentence instead of vanishing.
    /// </summary>
    public static IReadOnlyList<string> FilesIn(IEnumerable<string> dropped)
    {
        ArgumentNullException.ThrowIfNull(dropped);
        return dropped.SelectMany(path => Directory.Exists(path) ? DrawingsIn(path) : [path])
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MostFiles).ToList();
    }

    /// <summary>
    /// Reads files several at a time and hands each on as soon as it is done, from whatever thread read it.
    /// </summary>
    /// <exception cref="OperationCanceledException">It was stopped; files done before were handed on.</exception>
    public static void Read(IReadOnlyList<LaserFile> files, MaterialChoices materials, Action<ReadFile> done,
        CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(done);
        var options = new ParallelOptions
        {
            CancellationToken = cancel,
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount - 1, 1, 4),
        };
        try
        {
            Parallel.ForEach(files, options, file => done(Read(file, materials, cancel)));
        }
        catch (AggregateException) when (cancel.IsCancellationRequested)
        {
            // Several readers stopping at once is still one stop, not several errors.
            throw new OperationCanceledException(cancel);
        }
    }

    public static ReadFile Read(LaserFile file, MaterialChoices materials, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(materials);
        var drawing = DrawingImporter.Import(file.Path ?? file.Name, file.Choices.ToSettings(), cancel);

        // On brushed sheets a piece drawn a quarter turned is a different piece.
        var mayTurn = (file.Rows.Count > 0
            ? materials.Of(file.Rows[0].Kind).FirstOrDefault(sheet => sheet.Id == file.Rows[0].MaterialId)
            : materials.Guess(file.Name).Material)?.PartsMayTurn ?? true;
        return new ReadFile(file.Id, drawing, drawing.Failed ? [] : drawing.ToLaserItems("", 1, mayTurn));
    }

    private static IEnumerable<string> DrawingsIn(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        return Directory.EnumerateFiles(folder, "*", options)
            .Where(path => DrawingImporter.Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            .OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase);
    }
}
