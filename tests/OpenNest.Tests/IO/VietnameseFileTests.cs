using System.Globalization;
using System.IO.Compression;
using OpenNest.CNC.CuttingPlanning;
using OpenNest.CNC.CuttingStrategy;
using OpenNest.Engine.CuttingPlanning;
using OpenNest.IO;
using OpenNest.Localization;
using OpenNest.Posts.AmadaAmncF;
using OpenNest.Posts.Cincinnati;
using OpenNest.Posts.CincinnatiCIFiber;
using OpenNest.Posts.HyperthermPhoenix;
using OpenNest.Tests.CuttingPlanning;

namespace OpenNest.Tests.IO;

/// <summary>
/// The Vietnamese app writes the same files as the English one: a changed number or a translated
/// keyword in a program is a wrong cut. The language holds for a whole process, so this compares
/// only in a run of its own, with OPENNEST_LANGUAGE=vi.
/// </summary>
public class VietnameseFileTests
{
    private static readonly string[] Nests =
    {
        Path.Combine("test-data", "help-tutorial", "first-nest.nest"),
        Path.Combine("help", "samples", "auto-nest.nest"),
        Path.Combine("help", "samples", "common-lines.nest"),
    };

    private static readonly Dictionary<string, Func<IPostProcessor>> Posts = new()
    {
        ["Amada"] = () => new AmadaPostProcessor(),
        ["CL-707"] = () => new CincinnatiPostProcessor(new CincinnatiPostConfig { RequireLibraries = false }),
        ["CI Fiber"] = () => new CIFiberPostProcessor(new CIFiberPostConfig { HeadRaiseCode = "M47" }),
        ["Phoenix"] = () => new PhoenixPostProcessor(new PhoenixPostConfig { MaxTableX = 120 }),
    };

    [SkippableFact]
    public void NestAndDrawingFiles_AreTheSameInVietnamese()
    {
        foreach (var (english, vietnamese) in InBothLanguages(() => Nests.SelectMany(SavedFiles).ToList()))
        {
            Assert.Equal(english.Name, vietnamese.Name);
            Assert.True(english.Content == vietnamese.Content, $"{english.Name} differs in Vietnamese.");
        }
    }

    [SkippableFact]
    public void PostedPrograms_AreTheSameInVietnamese_ButForComments()
    {
        var posted = InBothLanguages(() => Posts.SelectMany(post =>
            new[] { Posted(post.Key, post.Value(), allParts: false), Posted(post.Key, post.Value(), allParts: true) }).ToList());

        foreach (var post in Posts.Keys)
            Assert.Contains(posted, pair => pair.English.Name.StartsWith(post) && pair.English.Content.Length > 300);
        foreach (var (english, vietnamese) in posted)
            Assert.Equal(WithoutComments(english.Content), WithoutComments(vietnamese.Content));
    }

    private static List<((string Name, string Content) English, (string Name, string Content) Vietnamese)> InBothLanguages(
        Func<List<(string Name, string Content)>> write)
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("OPENNEST_LANGUAGE") == "vi", "Needs a process of its own.");
        var culture = CultureInfo.CurrentCulture;
        try
        {
            Tr.Use("en");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var english = write();
            Tr.Use("vi");
            Assert.Equal("vi", Tr.Language);
            CultureInfo.CurrentCulture = AppCulture();
            var vietnamese = write();
            Assert.Equal(english.Count, vietnamese.Count);
            return english.Zip(vietnamese).ToList();
        }
        finally
        {
            Tr.Use("en");
            CultureInfo.CurrentCulture = culture;
        }
    }

    // As OpenNest.Product.ProductLanguage sets it.
    private static CultureInfo AppCulture()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("vi-VN").Clone();
        culture.NumberFormat.NumberDecimalSeparator = ".";
        culture.NumberFormat.NumberGroupSeparator = " ";
        culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        return culture;
    }

    /// <summary>The parts of the saved .nest, its second save after reading it back, and each drawing's DXF and SVG.</summary>
    private static IEnumerable<(string, string)> SavedFiles(string nest)
    {
        var read = Read(nest);
        var saved = Save(read);
        foreach (var (name, content) in Entries(saved))
            yield return ($"{nest}/{name}", content);
        foreach (var (name, content) in Entries(Save(new NestReader(new MemoryStream(saved)).Read())))
            yield return ($"{nest} again/{name}", content);
        foreach (var drawing in read.Drawings)
        {
            foreach (var extension in new[] { ".dxf", ".svg" })
            {
                var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
                CadExporter.ExportDrawing(path, drawing, read.Units);
                yield return ($"{nest}/{drawing.Name}{extension}", Geometry(File.ReadAllText(path)));
                File.Delete(path);
            }
        }
    }

    // A DXF's header holds the time it was written; its units and entities are what a machine reads.
    private static string Geometry(string file)
    {
        var entities = file.IndexOf("ENTITIES", StringComparison.Ordinal);
        var units = file.IndexOf("$INSUNITS", StringComparison.Ordinal);
        return units < 0 || entities < 0 ? file : file.Substring(units, 24) + file[entities..];
    }

    private static byte[] Save(Nest nest)
    {
        using var stream = new MemoryStream();
        Assert.True(new NestWriter(nest) { PreserveDateLastModified = true }.Write(stream));
        return stream.ToArray();
    }

    private static IEnumerable<(string, string)> Entries(byte[] archive)
    {
        using var zip = new ZipArchive(new MemoryStream(archive));
        foreach (var entry in zip.Entries)
        {
            using var content = new MemoryStream();
            using (var stream = entry.Open())
                stream.CopyTo(content);
            yield return (entry.FullName, Convert.ToBase64String(content.ToArray()));
        }
    }

    private static (string, string) Posted(string name, IPostProcessor post, bool allParts)
    {
        var job = allParts ? "the whole sheet" : "one part";
        using var stream = new MemoryStream();
        try
        {
            post.Post(Planned(name == "Amada" ? ("Stainless Steel", 0.078) : ("Mild Steel", 0.25), allParts), stream);
            return ($"{name} {job}", System.Text.Encoding.Latin1.GetString(stream.ToArray()));
        }
        // Some posts cannot raise the head, which the whole sheet needs; they refuse in both languages.
        catch (InvalidOperationException) when (allParts)
        {
            return ($"{name} {job}", "refused");
        }
    }

    /// <summary>The help's first nest with its cutting planned, or only the first part of it.</summary>
    private static Nest Planned((string Name, double Thickness) material, bool allParts)
    {
        var nest = Read(Nests[0]);
        nest.Material = new Material(material.Name);
        nest.Thickness = material.Thickness;
        var plate = nest.Plates[0];
        while (!allParts && plate.Parts.Count > 1)
            plate.Parts.RemoveAt(plate.Parts.Count - 1);

        var parameters = CuttingParametersSerializer.Deserialize(TutorialNestPlanningTests.Settings);
        var plan = CuttingPlanBatch.Capture([plate], parameters, preservePartOrder: false).Plan();
        Assert.Equal(CuttingCommitStatus.Applied, plan.Apply().Status);
        return nest;
    }

    // Comments are for people; (...) and ;... are how these controls mark them.
    private static string WithoutComments(string program) =>
        System.Text.RegularExpressions.Regex.Replace(program, @"\([^)\r\n]*\)|;[^\r\n]*", "");

    private static Nest Read(string nest) =>
        new NestReader(Path.Combine(PlanningCharacterizationTests.RepositoryRoot(), nest)).Read();
}
