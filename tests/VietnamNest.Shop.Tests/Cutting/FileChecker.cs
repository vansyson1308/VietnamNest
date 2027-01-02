using System.Diagnostics;
using System.Text.Json;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;

namespace VietnamNest.Shop.Tests.Cutting;

/// <summary>A folder for one test's files, checked by the Python reader in scripts/shop-checks.</summary>
internal sealed class FileChecker : IDisposable
{
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}");

    private readonly List<object> entries = [];

    public void Add(ExportedFile file, MachineFormat format, CutSheet sheet, double? gap = null,
        RouterSettings? router = null, int? maxSegments = null) => entries.Add(new
        {
            path = file.Path,
            kind = format.NeedsRouterSettings ? "gcode" : format.Extension[1..],
            size = new[] { sheet.Stock.LengthMm, sheet.Stock.WidthMm },
            gap,
            maxSegments = maxSegments ?? 1_000_000,
            parts = sheet.Parts.Select(part => new
            {
                rings = part.OnSheet().Paths.Select(Points),
                marks = part.Part.Marks.Select(mark => new
                {
                    closed = mark.Closed,
                    points = mark.Points.Select(part.Place).Select(Pair),
                }),
            }),
            router = router == null ? null : new Dictionary<string, object>
            {
                ["tool"] = router.ToolDiameterMm,
                ["thickness"] = router.ThicknessMm,
                ["through"] = router.ThroughMm,
                ["zero"] = router.Zero == RouterZero.TableTop ? "table" : "top",
                ["pass"] = router.DepthPerPassMm,
                ["tabs"] = router.TabsPerPart,
                ["tabWidth"] = router.TabWidthMm,
                ["tabHeight"] = router.TabHeightMm,
                ["marks"] = router.Marks == RouterMarks.SameFile,
                ["markDepth"] = router.MarkDepthMm,
                ["table"] = new[] { router.TableXMm ?? sheet.Stock.LengthMm, router.TableYMm ?? sheet.Stock.WidthMm },
            },
        });

    /// <summary>Runs the checker on everything added and forgets it.</summary>
    public (bool Passed, string Report) Run()
    {
        var manifest = Path.Combine(Folder, "manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { files = entries }));
        entries.Clear();
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(RepositoryRoot(), "scripts", "shop-checks", "check_export.py"));
        start.ArgumentList.Add(manifest);
        start.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var report = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode == 0, report + errors.Result);
    }

    public void AssertPasses()
    {
        var (passed, report) = Run();
        Assert.True(passed, report);
    }

    public void Dispose()
    {
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, recursive: true);
    }

    private static IEnumerable<double[]> Points(PathD path) => path.Select(Pair);

    private static double[] Pair(PointD point) => [point.x, point.y];

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "OpenNest.sln")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("OpenNest.sln was not found above the tests.");
    }
}
