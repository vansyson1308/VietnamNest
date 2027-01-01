using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Tests.Fonts;

/// <summary>Letters against the measures of outline_areas.py, which reads the font and its curves on its own.</summary>
public class OutlineAreaTests
{
    private const double Allowed = 0.002;

    /// <summary>Font, letter, area and edge length when a capital H is 1 high. Printed by outline_areas.py.</summary>
    public static TheoryData<string, char, double, double> Measured => new()
    {
        { nameof(TestFonts.Regular), 'H', 0.326575, 5.296718 },
        { nameof(TestFonts.Regular), 'O', 0.352486, 5.478867 },
        { nameof(TestFonts.Regular), 'S', 0.290648, 4.869281 },
        { nameof(TestFonts.Regular), 'Q', 0.380436, 5.984436 },
        { nameof(TestFonts.Regular), 'B', 0.383103, 6.056972 },
        { nameof(TestFonts.Regular), 'g', 0.328501, 5.800243 },
        { nameof(TestFonts.Regular), 'a', 0.255513, 4.647670 },
        { nameof(TestFonts.Regular), 'e', 0.255450, 4.659770 },
        { nameof(TestFonts.Regular), 'i', 0.111685, 2.305425 },
        { nameof(TestFonts.Regular), '8', 0.345507, 5.722449 },
        { nameof(TestFonts.Regular), '&', 0.350116, 6.093026 },
        { nameof(TestFonts.Regular), '%', 0.368647, 7.877074 },
        { nameof(TestFonts.Regular), 'Ê', 0.338432, 6.328088 },
        { nameof(TestFonts.Regular), 'Ế', 0.358448, 7.008349 },
        { nameof(TestFonts.Regular), 'ặ', 0.319295, 6.374152 },
        { nameof(TestFonts.Regular), 'ỹ', 0.280035, 5.464060 },
        { nameof(TestFonts.Regular), 'Đ', 0.397874, 6.402784 },
        { nameof(TestFonts.Bold), 'H', 0.589892, 5.402545 },
        { nameof(TestFonts.Bold), 'O', 0.601603, 5.189399 },
        { nameof(TestFonts.Bold), 'S', 0.491047, 5.020293 },
        { nameof(TestFonts.Bold), 'Q', 0.648340, 5.767689 },
        { nameof(TestFonts.Bold), 'B', 0.626440, 5.403053 },
        { nameof(TestFonts.Bold), 'g', 0.564778, 5.698728 },
        { nameof(TestFonts.Bold), 'a', 0.419387, 4.561692 },
        { nameof(TestFonts.Bold), 'e', 0.416156, 4.527608 },
        { nameof(TestFonts.Bold), 'i', 0.226777, 2.850636 },
        { nameof(TestFonts.Bold), '8', 0.548429, 5.272447 },
        { nameof(TestFonts.Bold), '&', 0.581169, 5.896242 },
        { nameof(TestFonts.Bold), '%', 0.524547, 7.871470 },
        { nameof(TestFonts.Bold), 'Ê', 0.560304, 6.371804 },
        { nameof(TestFonts.Bold), 'Ế', 0.588669, 7.173871 },
        { nameof(TestFonts.Bold), 'ặ', 0.519421, 6.659405 },
        { nameof(TestFonts.Bold), 'ỹ', 0.455910, 5.607939 },
        { nameof(TestFonts.Bold), 'Đ', 0.664614, 5.821670 },
    };

    [Theory]
    [MemberData(nameof(Measured))]
    public void Shape_MatchesTheIndependentMeasure(string font, char letter, double area, double edge)
    {
        var path = font == nameof(TestFonts.Bold) ? TestFonts.Bold : TestFonts.Regular;
        foreach (var height in new[] { 30.0, 100, 1200 })
        {
            var shape = TestFonts.Draw(path, letter, height);
            Assert.InRange(shape.Area / (area * height * height), 1 - Allowed, 1 + Allowed);
            Assert.InRange(shape.Perimeter / (edge * height), 1 - Allowed, 1 + Allowed);
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(300)]
    [InlineData(2500)]
    public void Flatten_KeepsEveryChordCloseToItsCurve(double height)
    {
        var font = FontFile.Open(TestFonts.Regular);
        var outline = font.Outline(font.GlyphIndex('S')).Place(height / font.CapHeight, 0, 0);
        var coarse = outline.ToRegion();
        var fine = outline.ToRegion(0.0005);
        // Nothing of the true letter lies further out than the tolerance, and nothing further in.
        Assert.Equal(0, fine.Subtract(coarse.Offset(0.022)).Area, 3);
        Assert.Equal(0, coarse.Subtract(fine.Offset(0.022)).Area, 3);
        Assert.True(coarse.Paths.Sum(path => path.Count) < 400 * Math.Sqrt(height / 300) + 60);
    }

    [Fact]
    public void Flatten_KeepsRealCorners()
    {
        var shape = TestFonts.Draw(TestFonts.Regular, 'E');
        Assert.Equal(12, shape.Paths.Single().Count);
    }

    [Fact]
    public void Shape_MergesStrokesThatOverlapInTheFont()
    {
        // The horn of Ơ is a contour of its own in DejaVu Sans, drawn across the O.
        var font = FontFile.Open(TestFonts.Regular);
        Assert.Equal(3, font.Outline(font.GlyphIndex('Ơ')).Contours.Count);
        Assert.Equal(2, TestFonts.Draw(TestFonts.Regular, 'Ơ').Paths.Count);
    }
}
