using System.Text.Json;
using VietnamNest.Shop.Importing;

namespace VietnamNest.Shop.Tests.Importing;

/// <summary>The drawings in Samples with what generate.py worked out about them on its own.</summary>
internal static class Sample
{
    public static readonly string Repository = FindRepository();

    private static readonly string Folder =
        Path.Combine(Repository, "tests", "VietnamNest.Shop.Tests", "Importing", "Samples");

    private static readonly JsonElement Truths =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "truth.json"))).RootElement;

    public static string PathOf(string name) => Path.Combine(Folder, name);

    public static JsonElement Truth(string name) => Truths.GetProperty(name);

    public static double Truth(string name, string value) => Truth(name).GetProperty(value).GetDouble();

    public static ImportedDrawing Import(string name, ImportSettings? settings = null)
    {
        var drawing = DrawingImporter.Import(PathOf(name), settings);
        Assert.False(drawing.Failed, $"{name}: {string.Join(" ", drawing.Notices.Select(notice => notice.Text))}");
        return drawing;
    }

    /// <summary>Everything the report said, for a failed assertion.</summary>
    public static string Describe(ImportedDrawing drawing) => string.Join('\n',
        drawing.Pieces.Select(Describe)
            .Concat(drawing.Issues.Select(issue => $"{issue.Kind} {issue.Fixed} {issue.Text} [{issue.X}, {issue.Y}]"))
            .Concat(drawing.Notices.Select(notice => notice.Text)));

    private static string Describe(ImportedPiece piece)
    {
        var shape = piece.Shape;
        return $"piece {piece.Group}: area {shape.Area:0.###}, paths {shape.Paths.Count}, "
            + $"at {shape.MinX:0.##},{shape.MinY:0.##} size {shape.Width:0.##} x {shape.Height:0.##}";
    }

    private static string FindRepository()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, "OpenNest.sln")))
                return at.FullName;
        }
        throw new DirectoryNotFoundException("OpenNest.sln");
    }
}

/// <summary>A file that goes away with the test.</summary>
internal sealed class TempFile : IDisposable
{
    public TempFile(string extension, string text) : this(extension, System.Text.Encoding.UTF8.GetBytes(text))
    {
    }

    public TempFile(string extension, byte[] content)
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllBytes(Path, content);
    }

    public string Path { get; }

    public void Dispose() => File.Delete(Path);
}
