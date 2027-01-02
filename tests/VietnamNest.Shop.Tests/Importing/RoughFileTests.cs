using System.Text.Json;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;

namespace VietnamNest.Shop.Tests.Importing;

/// <summary>
/// Files with the faults customers really send, written by rough.py with the truth about each. A wrong area or a
/// missing hole that nobody is told about costs the shop a sheet.
/// </summary>
public class RoughFileTests
{
    private static readonly JsonElement Truths =
        JsonDocument.Parse(File.ReadAllText(Sample.PathOf("Rough/truth.json"))).RootElement;

    public static TheoryData<string> Names
    {
        get
        {
            var names = new TheoryData<string>();
            foreach (var file in Truths.EnumerateObject())
                names.Add(file.Name);
            return names;
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Import_Is_Right_Or_Says_It_May_Not_Be(string name)
    {
        var truth = Truths.GetProperty(name);
        var drawing = DrawingImporter.Import(Sample.PathOf("Rough/" + name));
        var isTold = drawing.Failed || FileReport.Doubts(drawing).Count > 0 || FileReport.SizeDoubt(drawing) != "";
        var isRight = !drawing.Failed && IsAsWanted(drawing.Pieces, truth);

        var seen = $"{name}, wanted {truth}\n{Sample.Describe(drawing)}";
        if (truth.GetProperty("clean").GetBoolean())
            Assert.True(isRight && !isTold, $"Should be read without a word. {seen}");
        else if (truth.TryGetProperty("told", out _))
            Assert.True(isTold, $"Nobody is told. {seen}");
        else
            Assert.True(isRight || isTold, $"Wrong and nobody is told. {seen}");
    }

    private static bool IsAsWanted(IReadOnlyList<ImportedPiece> pieces, JsonElement truth)
    {
        var area = truth.GetProperty("area").GetDouble();
        return pieces.Count == truth.GetProperty("pieces").GetInt32()
            && pieces.Sum(piece => piece.Shape.Paths.Count - 1) == truth.GetProperty("holes").GetInt32()
            && Math.Abs(pieces.Sum(piece => piece.Shape.Area) - area) < area / 1000;
    }
}
