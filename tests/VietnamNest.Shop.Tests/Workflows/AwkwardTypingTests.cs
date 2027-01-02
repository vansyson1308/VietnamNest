using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>What people really type, paste and drag in: it has to work, or say what to do.</summary>
[Collection(TimedTests.Name)]
public sealed class AwkwardTypingTests : IDisposable
{
    private const string Loose = "PHO\u031B\u0309 BE\u0302\u0301P CO\u0302\u0309";

    private readonly ShopFloor floor = new();

    public void Dispose() => floor.Dispose();

    private SignDraft Draft(string text, double height = 300, string kind = "mica-sang-nhom") =>
        floor.Session.DraftSign(ShopFloor.Sign(kind, (text, height)), new Customer());

    [Theory]
    [InlineData(Loose)]
    [InlineData("  PHỞ BẾP CỔ   ")]
    [InlineData("PHỞ\u00A0BẾP\u00A0CỔ")]
    [InlineData("\uFEFFPHỞ\u200B BẾP CỔ\u200D")]
    [InlineData("𝐏𝐇𝐎\u031B\u0309 𝐁𝐄\u0302\u0301𝐏 𝐂𝐎\u0302\u0309")]
    [InlineData("ＰＨỞ ＢẾＰ ＣỔ")]
    public void Pasted_Text_Gives_The_Same_Sign_As_Typed_Text(string pasted)
    {
        Assert.Equal("PHỞ BẾP CỔ", Loose.Normalize(NormalizationForm.FormC));
        var (typed, other) = (Draft("PHỞ BẾP CỔ").Build, Draft(pasted).Build);
        Assert.Equal(typed.Artwork.Glyphs.Select(glyph => glyph.Text), other.Artwork.Glyphs.Select(glyph => glyph.Text));
        Assert.Equal(typed.Artwork.WidthMm, other.Artwork.WidthMm, 2);
        Assert.Equal(typed.Parts.Select(part => (part.Name, part.Quantity)),
            other.Parts.Select(part => (part.Name, part.Quantity)));
        Assert.Equal(typed.Notices.Select(notice => notice.Text), other.Notices.Select(notice => notice.Text));
    }

    [Fact]
    public void Heart_From_A_Phone_Is_Cut_Like_A_Plain_One()
    {
        var sign = Draft("YÊU \u2764\uFE0F", 300, "cat-phang");
        Assert.Equal("\u2764", sign.Build.Artwork.Glyphs[^1].Text);
        Assert.DoesNotContain(sign.Notices, notice => notice.Level == NoticeLevel.Problem);
    }

    [Theory]
    [InlineData("TRÀ SỮA 🧋", 6)]
    [InlineData("🧋🍜", 0)]
    public void Picture_Letters_Are_Named_And_Left_Out(string text, int letters)
    {
        var sign = Draft(text);
        Assert.Equal(letters, sign.Build.Artwork.Glyphs.Count);
        Assert.Contains(sign.Notices, notice => notice.Level == NoticeLevel.Problem && notice.Text.Contains("🧋"));
    }

    /// <summary>The height a notice asks for, typed in, leaves no complaint about height.</summary>
    [Theory]
    [InlineData("mica-sang-nhom", 120)]
    [InlineData("mica-sang-nhom", 300)]
    [InlineData("inox-mat-mica", 300)]
    public void Height_A_Notice_Asks_For_Is_Enough_Once_Typed_In(string kind, double height)
    {
        foreach (var letter in "KÝSGR365&".Select(letter => letter.ToString()))
        {
            var asked = HeightsAskedFor(Draft(letter, height, kind)).DefaultIfEmpty(height).Max();
            Assert.True(!HeightsAskedFor(Draft(letter, asked, kind)).Any(), $"{letter}: {asked} mm is not enough");
        }
    }

    private static IEnumerable<double> HeightsAskedFor(SignDraft sign) => sign.Notices
        .Select(notice => Regex.Match(notice.Text, @"cao từ ([\d.]+) mm")).Where(found => found.Success)
        .Select(found => double.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(80)]
    [InlineData(1500)]
    [InlineData(6000)]
    public void Any_Size_Is_Answered_In_Time(double height)
    {
        foreach (var kind in SignConstructions.Defaults().Select(kind => kind.Id))
        {
            var clock = Stopwatch.StartNew();
            var sign = Draft("Bếp Ỵ", height, kind);
            Assert.InRange(clock.Elapsed.TotalSeconds, 0, 8);
            OrderChecks.ReadsWell(sign.Notices);
            Assert.True(height > 20 || sign.Notices.Any(notice => notice.Level == NoticeLevel.Problem),
                $"{kind} at {height} mm is called fine");
        }
    }

    [Fact]
    public void Broken_Font_File_Is_Named_And_Nothing_Falls_Over()
    {
        var path = Path.Combine(floor.Session.Folder.Root, "hong.ttf");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, File.ReadAllBytes(TestFonts.Bold)[..5000]);
        var spec = ShopFloor.Sign("mica-sang-nhom", ("PHỞ", 300));
        spec = spec with { Lines = [spec.Lines[0] with { Font = new FontChoice("Hỏng", "", path) }] };
        var notice = Assert.Single(floor.Session.DraftSign(spec, new Customer()).Notices);
        Assert.Equal(NoticeLevel.Problem, notice.Level);
        Assert.Contains("font", notice.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Typing_A_Long_Sign_Keeps_Up()
    {
        const string text = "CÔNG TY TNHH THƯƠNG MẠI DỊCH VỤ XÂY DỰNG NGUYỄN HOÀNG PHÚC ÂN";
        Draft("A");
        var slowest = TimeSpan.Zero;
        for (var length = 40; length <= text.Length; length++)
        {
            var clock = Stopwatch.StartNew();
            Draft(text[..length], 300);
            slowest = clock.Elapsed > slowest ? clock.Elapsed : slowest;
        }
        Assert.InRange(slowest.TotalSeconds, 0, 1.5);
    }
}
