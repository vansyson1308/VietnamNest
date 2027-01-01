using System.Globalization;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Tests.Pricing;

public class VietnameseMoneyTests
{
    [Theory]
    [InlineData(0, "0 đ")]
    [InlineData(999, "999 đ")]
    [InlineData(1000, "1.000 đ")]
    [InlineData(1234567, "1.234.567 đ")]
    [InlineData(-50000, "-50.000 đ")]
    [InlineData(1250000000000, "1.250.000.000.000 đ")]
    public void Format_GroupsWithPoints(long vnd, string expected)
    {
        foreach (var culture in new[] { "", "vi-VN", "en-US", "fr-FR" })
            Assert.Equal(expected, In(culture, () => VietnameseMoney.Format(vnd)));
    }

    // Written out by hand, not taken from the code.
    [Theory]
    [InlineData(0, "Không đồng")]
    [InlineData(1, "Một đồng")]
    [InlineData(4, "Bốn đồng")]
    [InlineData(5, "Năm đồng")]
    [InlineData(10, "Mười đồng")]
    [InlineData(11, "Mười một đồng")]
    [InlineData(14, "Mười bốn đồng")]
    [InlineData(15, "Mười lăm đồng")]
    [InlineData(20, "Hai mươi đồng")]
    [InlineData(21, "Hai mươi mốt đồng")]
    [InlineData(24, "Hai mươi tư đồng")]
    [InlineData(25, "Hai mươi lăm đồng")]
    [InlineData(55, "Năm mươi lăm đồng")]
    [InlineData(99, "Chín mươi chín đồng")]
    [InlineData(100, "Một trăm đồng")]
    [InlineData(101, "Một trăm lẻ một đồng")]
    [InlineData(104, "Một trăm lẻ bốn đồng")]
    [InlineData(105, "Một trăm lẻ năm đồng")]
    [InlineData(110, "Một trăm mười đồng")]
    [InlineData(111, "Một trăm mười một đồng")]
    [InlineData(115, "Một trăm mười lăm đồng")]
    [InlineData(121, "Một trăm hai mươi mốt đồng")]
    [InlineData(444, "Bốn trăm bốn mươi tư đồng")]
    [InlineData(555, "Năm trăm năm mươi lăm đồng")]
    [InlineData(1000, "Một nghìn đồng chẵn")]
    [InlineData(1001, "Một nghìn không trăm lẻ một đồng")]
    [InlineData(1010, "Một nghìn không trăm mười đồng")]
    [InlineData(1500, "Một nghìn năm trăm đồng")]
    [InlineData(10000, "Mười nghìn đồng chẵn")]
    [InlineData(21000, "Hai mươi mốt nghìn đồng chẵn")]
    [InlineData(105000, "Một trăm lẻ năm nghìn đồng chẵn")]
    [InlineData(200000, "Hai trăm nghìn đồng chẵn")]
    [InlineData(1000000, "Một triệu đồng chẵn")]
    [InlineData(1000005, "Một triệu không trăm lẻ năm đồng")]
    [InlineData(1005000, "Một triệu không trăm lẻ năm nghìn đồng chẵn")]
    [InlineData(1050000, "Một triệu không trăm năm mươi nghìn đồng chẵn")]
    [InlineData(1234567, "Một triệu hai trăm ba mươi tư nghìn năm trăm sáu mươi bảy đồng")]
    [InlineData(2450000, "Hai triệu bốn trăm năm mươi nghìn đồng chẵn")]
    [InlineData(15000000, "Mười lăm triệu đồng chẵn")]
    [InlineData(223570000, "Hai trăm hai mươi ba triệu năm trăm bảy mươi nghìn đồng chẵn")]
    [InlineData(1000000000, "Một tỷ đồng chẵn")]
    [InlineData(1000000001, "Một tỷ không trăm lẻ một đồng")]
    [InlineData(1005000000, "Một tỷ không trăm lẻ năm triệu đồng chẵn")]
    [InlineData(1050000000, "Một tỷ không trăm năm mươi triệu đồng chẵn")]
    [InlineData(21500000000, "Hai mươi mốt tỷ năm trăm triệu đồng chẵn")]
    [InlineData(1000000000000, "Một nghìn tỷ đồng chẵn")]
    [InlineData(1234000000000, "Một nghìn hai trăm ba mươi tư tỷ đồng chẵn")]
    [InlineData(2004000000700, "Hai nghìn không trăm lẻ bốn tỷ bảy trăm đồng")]
    [InlineData(1000000000000000000, "Một tỷ tỷ đồng chẵn")]
    [InlineData(-150000, "Âm một trăm năm mươi nghìn đồng chẵn")]
    [InlineData(-1, "Âm một đồng")]
    public void InWords_ReadsAsVietnamesePeopleDo(long vnd, string expected) =>
        Assert.Equal(expected, VietnameseMoney.InWords(vnd));

    [Fact]
    public void InWords_ReadsTheLargestAndSmallestAmounts()
    {
        Assert.EndsWith("tám trăm lẻ bảy đồng", VietnameseMoney.InWords(long.MaxValue));
        Assert.EndsWith("tám trăm lẻ tám đồng", VietnameseMoney.InWords(long.MinValue));
        Assert.StartsWith("Âm chín tỷ hai trăm hai mươi ba triệu", VietnameseMoney.InWords(long.MinValue));
    }

    [Theory]
    [InlineData(2.8, "2.8")]
    [InlineData(3, "3")]
    [InlineData(1234.567, "1234.57")]
    [InlineData(0.005, "0.01")]
    public void Number_UsesAPointWhateverTheLanguage(double value, string expected) =>
        Assert.Equal(expected, In("vi-VN", () => PriceText.Number(value)));

    private static string In(string culture, Func<string> write)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            return write();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
