using VietnamNest.Shop.LaserQuotes;

namespace VietnamNest.Shop.Tests.LaserQuotes;

public class QuantityListTests
{
    [Fact]
    public void Parse_Reads_Two_Columns_From_Excel()
    {
        var lines = QuantityList.Parse("Mặt bích\t10\r\nKe góc\t25\r\n");

        Assert.Equal([new QuantityLine("Mặt bích", 10), new QuantityLine("Ke góc", 25)], lines);
    }

    [Fact]
    public void Parse_Follows_The_Headings_Wherever_The_Columns_Are()
    {
        var lines = QuantityList.Parse(
            "STT\tTên chi tiết\tVật liệu\tSL\tGhi chú\n1\tP01\tThép 3mm\t12\tgấp 2\n2\tP02\tInox\t1.000\t\n");

        Assert.Equal([new QuantityLine("P01", 12), new QuantityLine("P02", 1000)], lines);
    }

    [Theory]
    [InlineData("nắp hộp: 5 cái", "nắp hộp", 5)]
    [InlineData("ke goc 20", "ke goc", 20)]
    [InlineData("ke goc x20", "ke goc", 20)]
    [InlineData("1001\t4", "1001", 4)]
    [InlineData("1\t1001\t4", "1001", 4)]
    [InlineData("1001\t4 cái", "1001", 4)]
    [InlineData("P01;7", "P01", 7)]
    public void Parse_Understands_How_People_Write_It(string text, string name, int quantity) =>
        Assert.Equal([new QuantityLine(name, quantity)], QuantityList.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("chào anh\nem gửi file")]
    [InlineData("P01\t0")]
    [InlineData("P01\t2.5")]
    [InlineData("P01\t-3")]
    public void Parse_Leaves_Out_What_Is_No_Count(string text) => Assert.Empty(QuantityList.Parse(text));

    [Fact]
    public void Key_Matches_Names_Typed_Differently() =>
        Assert.Equal(QuantityList.Key("Mặt-Bích 01.DXF"), QuantityList.Key("mat bich 01"));
}
