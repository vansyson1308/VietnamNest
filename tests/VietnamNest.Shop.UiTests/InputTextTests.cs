using OpenNest.Product;

namespace VietnamNest.Shop.UiTests;

public sealed class InputTextTests
{
    [Theory]
    [InlineData("12,5", 12.5)]
    [InlineData("12.5", 12.5)]
    [InlineData(" 2 440 ", 2440)]
    [InlineData("1,220.5", 1220.5)]
    [InlineData("-3", -3)]
    [InlineData("30cm", 300)]
    [InlineData("1.2 m", 1200)]
    [InlineData("300mm", 300)]
    public void NumberText_Reads_What_People_Type(string text, double expected) =>
        Assert.Equal(expected, NumberText.Parse(text, "mm"));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12x")]
    [InlineData(".")]
    [InlineData("--3")]
    public void NumberText_Refuses_Other_Text(string text) => Assert.Null(NumberText.Parse(text, "mm"));

    [Fact]
    public void NumberText_Takes_Centimeters_Only_For_Lengths() => Assert.Null(NumberText.Parse("30cm", "%"));

    [Theory]
    [InlineData("1500000", 1_500_000)]
    [InlineData("1.500.000", 1_500_000)]
    [InlineData("1,500,000 đ", 1_500_000)]
    [InlineData("1.5tr", 1_500_000)]
    [InlineData("1,5 triệu", 1_500_000)]
    [InlineData("1tr5", 1_500_000)]
    [InlineData("1tr25", 1_250_000)]
    [InlineData("1tr250", 1_250_000)]
    [InlineData("250k", 250_000)]
    [InlineData("250 nghìn", 250_000)]
    [InlineData("2 tỷ", 2_000_000_000)]
    [InlineData("0", 0)]
    public void MoneyText_Reads_What_People_Type(string text, long expected) =>
        Assert.Equal(expected, MoneyText.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("1.5")]
    [InlineData("12.34.567")]
    [InlineData("-5")]
    [InlineData("1.5tr5")]
    [InlineData("nhiều")]
    [InlineData("99999999999999999999")]
    public void MoneyText_Refuses_What_Is_Unclear(string text) => Assert.Null(MoneyText.Parse(text));

    [Fact]
    public void PlainText_Finds_Words_Without_Marks()
    {
        Assert.True(PlainText.Matches("Quán Cà Phê Đông", "ca phe dong"));
        Assert.False(PlainText.Matches("Quán Cà Phê Đông", "tra da"));
    }
}
