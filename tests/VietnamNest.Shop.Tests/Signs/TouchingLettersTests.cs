using System.Text.RegularExpressions;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Workflows;

namespace VietnamNest.Shop.Tests.Signs;

/// <summary>Letters that run into each other are told of, and the spacing the notice asks for parts them.</summary>
public sealed class TouchingLettersTests : IDisposable
{
    private const string Trouble = "chồng lên nhau";

    private readonly ShopFloor floor = new();

    public void Dispose() => floor.Dispose();

    [Theory]
    [InlineData("mica-sang-nhom")]
    [InlineData("cat-phang")]
    public void TightLetters_AreTold_AndTheAdvisedSpacingPartsThem(string construction)
    {
        var spec = ShopFloor.Sign(construction, ("HỮU NGHĨA", 300));
        var tight = WithLines(spec, line => line with { LetterSpacingMm = -40 });
        var notice = Assert.Single(Troubles(tight));
        Assert.Equal(NoticeLevel.Problem, notice.Level);
        Assert.NotEmpty(notice.Glyphs);
        var advised = double.Parse(Regex.Match(notice.Text, @"các chữ từ (-?\d+) mm").Groups[1].Value);
        Assert.InRange(advised, -40, 30);
        var asTold = WithLines(spec, line => line with { LetterSpacingMm = advised });
        Assert.Empty(Troubles(asTold));
        AssertApart(asTold);
        Assert.NotEmpty(Troubles(WithLines(spec, line => line with { LetterSpacingMm = advised - 2 })));
    }

    [Fact]
    public void AccentInTheLineAbove_IsTold_AndTheAdvisedGapPartsThem()
    {
        var spec = ShopFloor.Sign("mica-sang-nhom", ("PHỞ", 200), ("BÒ ẤN ĐỘ", 400));
        var close = WithLines(spec, line => line with { GapBelowMm = 60 });
        var notice = Assert.Single(Troubles(close));
        var advised = double.Parse(Regex.Match(notice.Text, @"dòng dưới từ (\d+) mm").Groups[1].Value);
        Assert.InRange(advised, 61, 250);
        var asTold = WithLines(spec, line => line with { GapBelowMm = advised });
        Assert.Empty(Troubles(asTold));
        AssertApart(asTold);
    }

    [Fact]
    public void LettersCutOutOfAPanel_MayTouch()
    {
        var spec = WithLines(ShopFloor.Sign("alu-khoet", ("HỮU", 300)), line => line with { LetterSpacingMm = -40 });
        Assert.Empty(Troubles(spec));
    }

    [Fact]
    public void UsualSpacing_IsNotTroubled() =>
        Assert.Empty(Troubles(ShopFloor.Sign("mica-sang-nhom", ("NHA KHOA", 300), ("Số 12", 120))));

    private static SignSpec WithLines(SignSpec spec, Func<SignLine, SignLine> change) =>
        spec with { Lines = spec.Lines.Select(change).ToList() };

    private SignBuild Build(SignSpec spec) => floor.Session.DraftSign(spec, new Customer()).Build;

    private List<Notice> Troubles(SignSpec spec) =>
        Build(spec).Notices.Where(notice => notice.Text.Contains(Trouble)).ToList();

    private void AssertApart(SignSpec spec)
    {
        var letters = Build(spec).Artwork.Glyphs.Select(glyph => glyph.Shape).ToList();
        var all = letters.Sum(letter => letter.Area);
        Assert.Equal(all, Region.UnionAll(letters).Area, 1);
    }
}
