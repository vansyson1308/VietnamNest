using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Signs;

public class PartNamesTests
{
    [Theory]
    [InlineData("A", "chữ A")]
    [InlineData("7", "số 7")]
    [InlineData(",", "dấu phẩy")]
    [InlineData("&", "ký hiệu &")]
    public void Letters_Names_A_Mark_That_Is_Easily_Overlooked(string text, string expected) =>
        Assert.Equal(expected, PartNames.Letters([text]));
}
