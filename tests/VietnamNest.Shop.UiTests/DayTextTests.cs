using OpenNest.Product;

namespace VietnamNest.Shop.UiTests;

public sealed class DayTextTests
{
    private static readonly DateOnly Today = new(2027, 1, 30);

    [Theory]
    [InlineData("2/2", "02/02/2027")]
    [InlineData("2-2-27", "02/02/2027")]
    [InlineData("02/02/2027", "02/02/2027")]
    [InlineData("25/01/2027", "25/01/2027")]
    [InlineData("25-1-27", "25/01/2027")]
    [InlineData("25.1.2027", "25/01/2027")]
    [InlineData("15/1", "15/01/2028")]
    [InlineData("30", "30/01/2027")]
    [InlineData("5", "05/02/2027")]
    [InlineData("29", "29/03/2027")]
    public void Parse_Reads_Days_As_People_Say_Them(string text, string expected) =>
        Assert.Equal(expected, DayText.Format(DayText.Parse(text, Today)));

    [Theory]
    [InlineData("")]
    [InlineData("mai")]
    [InlineData("32/1")]
    [InlineData("30/2/2027")]
    [InlineData("1/13")]
    public void Parse_Refuses_What_Is_No_Day(string text) => Assert.Null(DayText.Parse(text, Today));
}
