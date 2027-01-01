using System.Text;
using VietnamNest.Shop.Fonts;
using Xunit.Abstractions;

namespace VietnamNest.Shop.Tests.Fonts;

public class DiacriticsTests(ITestOutputHelper output)
{
    // Separate pieces of each letter of VietnameseLetters.Lower and Upper in both DejaVu Sans fonts,
    // counted from scan lines by outline_areas.py.
    private const string LowerPieces = "2222223333323333312222223333322223222222333331222222222212222222222";
    private const string UpperPieces = "2222223333323333312222223333322222222222333331222222222212222222222";

    public static TheoryData<string> Fonts()
    {
        var data = new TheoryData<string>();
        foreach (var path in TestFonts.Vietnamese())
            data.Add(path);
        return data;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shape_HasTheCountedPieces(bool isBold)
    {
        var path = isBold ? TestFonts.Bold : TestFonts.Regular;
        var counts = VietnameseLetters.All.Select(letter => TestFonts.Draw(path, letter).Pieces().Count);
        Assert.Equal(LowerPieces + UpperPieces, string.Concat(counts));
    }

    [Theory]
    [MemberData(nameof(Fonts))]
    public void NamePieces_NamesEveryMarkOnceOnEveryLetter(string path)
    {
        var font = FontFile.Open(path);
        var wrong = new List<string>();
        var joined = new List<string>();
        foreach (var letter in VietnameseLetters.All)
        {
            var pieces = Diacritics.NamePieces(font, letter, TestFonts.Draw(path, letter));
            var names = string.Join(" | ", pieces.Select(piece => piece.Name));
            var expected = ExpectedParts(letter);
            if (!IsRight(pieces, expected))
                wrong.Add($"{letter}: {names}");
            var fused = expected.Contains("móc") || expected.Exists(part => part.StartsWith("gạch")) ? 1 : 0;
            if (pieces.Count != expected.Count - fused)
                joined.Add($"{letter}: {names}");
        }
        output.WriteLine($"{font.FullName}: {joined.Count} letters with joined marks: {string.Join("; ", joined)}");
        Assert.True(wrong.Count == 0, $"{font.FullName}\n{string.Join("\n", wrong)}");
        Assert.True(joined.Count <= VietnameseLetters.All.Length / 10, string.Join("\n", joined));
    }

    [Fact]
    public void NamePieces_TakesAnySizeAndPlace()
    {
        var font = FontFile.Open(TestFonts.Regular);
        var shape = TestFonts.Draw(TestFonts.Regular, 'Ế', 730).Move(1234, -567);
        var pieces = Diacritics.NamePieces(font, 'Ế', shape);
        Assert.Equal("dấu sắc|mũ|thân chữ", SortedNames(pieces));
        Assert.Equal(shape.Area, pieces.Sum(piece => piece.Shape.Area), 1);
        Assert.Equal(shape.MinX, pieces.Single(piece => piece.IsBody).Shape.MinX, 2);
        Assert.Equal(shape.MaxY, pieces.Single(piece => piece.Name == "dấu sắc").Shape.MaxY, 2);
    }

    [Theory]
    [InlineData('i', "chấm trên i|thân chữ")]
    [InlineData('j', "chấm trên j|thân chữ")]
    [InlineData('ị', "chấm trên i|dấu nặng|thân chữ")]
    [InlineData('A', "thân chữ")]
    [InlineData('ơ', "thân chữ và móc")]
    [InlineData('Ự', "dấu nặng|thân chữ và móc")]
    [InlineData('Đ', "thân chữ và gạch ngang chữ Đ")]
    [InlineData('%', "gạch chéo|vòng phải|vòng trái")]
    [InlineData(':', "chấm dưới|chấm trên")]
    [InlineData('!', "chấm dưới|nét trên")]
    [InlineData('=', "gạch dưới|gạch trên")]
    [InlineData('ö', "dấu|dấu|thân chữ")]
    public void NamePieces_NamesOtherCharacters(char letter, string expected)
    {
        var pieces = Diacritics.NamePieces(FontFile.Open(TestFonts.Regular), letter,
            TestFonts.Draw(TestFonts.Regular, letter));
        Assert.Equal(expected, SortedNames(pieces));
        Assert.Single(pieces, piece => piece.IsBody);
    }

    [Fact]
    public void NamePieces_KeepsTheNameOfMarksThatTouch()
    {
        // Ấ with its accent sunk into the circumflex, as tight display fonts draw it.
        var font = FontFile.Open(TestFonts.Regular);
        var pieces = Diacritics.NamePieces(font, 'Ấ', TestFonts.Draw(TestFonts.Regular, 'Ấ'));
        var accent = pieces.Single(piece => piece.Name == "dấu sắc").Shape;
        var hat = pieces.Single(piece => piece.Name == "mũ").Shape;
        var sunk = accent.Move((hat.MinX + hat.MaxX - accent.MinX - accent.MaxX) / 2, hat.MaxY - accent.MinY - 3);
        var tight = pieces.Single(piece => piece.IsBody).Shape.Union(hat).Union(sunk);
        Assert.Equal("mũ và dấu sắc|thân chữ", SortedNames(Diacritics.NamePieces(font, 'Ấ', tight)));
    }

    private static string SortedNames(IReadOnlyList<NamedPiece> pieces) =>
        string.Join("|", pieces.Select(piece => piece.Name).Order(StringComparer.Ordinal));

    private static bool IsRight(IReadOnlyList<NamedPiece> pieces, List<string> expected)
    {
        var parts = pieces.SelectMany(piece => piece.Name.Split([", ", " và "], StringSplitOptions.None));
        if (pieces.Count(piece => piece.IsBody) != 1
            || !parts.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)))
            return false;
        var body = pieces.Single(piece => piece.IsBody).Shape;
        foreach (var piece in pieces.Where(piece => !piece.IsBody))
        {
            var middle = (piece.Shape.MinY + piece.Shape.MaxY) / 2;
            var isBelow = piece.Name == "dấu nặng";
            if (isBelow ? middle > body.MinY + body.Height / 3 : middle < body.MinY + 0.8 * body.Height)
                return false;
        }
        return HasToneOverHat(pieces);
    }

    /// <summary>A tone stands on the circumflex or breve or beside its top, never lower.</summary>
    private static bool HasToneOverHat(IReadOnlyList<NamedPiece> pieces)
    {
        var hat = pieces.FirstOrDefault(piece => piece.Name is "mũ" or "trăng");
        var tone = pieces.FirstOrDefault(piece => piece.Name is "dấu sắc" or "dấu huyền" or "dấu hỏi" or "dấu ngã");
        return hat is null || tone is null
            || tone.Shape.MinY + tone.Shape.MaxY > hat.Shape.MinY + hat.Shape.MaxY;
    }

    private static List<string> ExpectedParts(char letter)
    {
        if (letter is 'đ' or 'Đ')
            return ["thân chữ", $"gạch ngang chữ {letter}"];
        var marks = letter.ToString().Normalize(NormalizationForm.FormD);
        var parts = new List<string> { "thân chữ" };
        (char Mark, string Name)[] names =
        [
            ('\u0302', "mũ"), ('\u0306', "trăng"), ('\u031B', "móc"), ('\u0301', "dấu sắc"), ('\u0300', "dấu huyền"),
            ('\u0309', "dấu hỏi"), ('\u0303', "dấu ngã"), ('\u0323', "dấu nặng"),
        ];
        parts.AddRange(names.Where(name => marks.Contains(name.Mark)).Select(name => name.Name));
        if (letter == 'ị')
            parts.Add("chấm trên i");
        return parts;
    }
}
