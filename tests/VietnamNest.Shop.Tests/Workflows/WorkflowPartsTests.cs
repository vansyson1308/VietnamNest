using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>The small rules behind <see cref="ShopSession"/>.</summary>
public sealed class WorkflowPartsTests
{
    [Theory]
    [InlineData(100L, new[] { 1.0, 1, 1 })]
    [InlineData(-1_000_001L, new[] { 0.3, 0, 0.1, 7 })]
    [InlineData(892_000L, new[] { 1e-9, 5, 3, 3, 3, 3, 3 })]
    public void Shares_Add_Up_And_Stay_Within_A_Dong(long vnd, double[] weights)
    {
        var shares = SheetShares.Divide(vnd, weights);
        Assert.Equal(vnd, shares.Sum());
        foreach (var (share, weight) in shares.Zip(weights))
            Assert.InRange(share - vnd * weight / weights.Sum(), -1, 1);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(53, "BB")]
    public void Sign_Is_Found_Again_From_A_Part_Code(int sign, string letters)
    {
        Assert.Equal(letters, SignCodes.PrefixOf(sign, 60));
        Assert.Equal(sign, SignCodes.SignOf($"{letters}3-1-M", 60));
        Assert.Equal(sign, SignCodes.SignOf($"{letters}-N1", 60));
        Assert.Equal(0, SignCodes.SignOf("N1", 1));
    }

    [Fact]
    public void File_Codes_Are_Short_And_Never_Shared()
    {
        var prices = SamplePrices.Create();
        Assert.Equal("MTS3", FileCodes.For(prices.Material("mica-sua-3")!, null));
        Assert.Equal("F10", FileCodes.For(prices.Material("formex-10")!, null));
        Assert.Equal("03I6", FileCodes.For(prices.Material("inox-304-0.6")!, "BG-2701-003"));
        var codes = FileCodes.MakeUnique(prices.Materials.Take(20).Select(item => FileCodes.For(item, "BG-2701-012")));
        Assert.Equal(20, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-Z0-9]{1,4}$", code));
    }

    [Fact]
    public void Digest_Never_Drops_A_Problem()
    {
        var notices = Enumerable.Range(0, 20)
            .Select(i => new Notice(i < 8 ? NoticeLevel.Problem : NoticeLevel.Info, $"Câu {i}.") { Glyphs = [i] });
        var digest = NoticeDigest.Of(notices);
        Assert.Equal(8, digest.Count(notice => notice.Level == NoticeLevel.Problem));
        Assert.Equal(9, digest.Count);
        Assert.Equal(Enumerable.Range(8, 12), digest[^1].Glyphs);
    }

    [Fact]
    public void Digest_Says_The_Same_Thing_Once()
    {
        var same = new[] { 3, 1 }.Select(glyph => new Notice(NoticeLevel.Info, "Giống nhau.") { Glyphs = [glyph] });
        Assert.Equal([1, 3], Assert.Single(NoticeDigest.Of(same)).Glyphs);
    }
}
