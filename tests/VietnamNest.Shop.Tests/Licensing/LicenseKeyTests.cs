using System.Security.Cryptography;
using VietnamNest.Shop.Licensing;

namespace VietnamNest.Shop.Tests.Licensing;

public sealed class LicenseKeyTests : IDisposable
{
    private readonly ECDsa seller = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private static LicenseKey Sample() => new()
    {
        ShopName = "Quảng cáo Ánh Dương – Đống Đa",
        IssuedOn = new DateOnly(2027, 2, 28),
        Seats = 3,
        Computers = ["7K2M-9QXA", "0000-0001"],
    };

    public void Dispose() => seller.Dispose();

    [Fact]
    public void Read_GivesBackWhatWasSigned()
    {
        var read = LicenseKey.Read(Sample().Sign(seller), seller);
        Assert.Equal("Quảng cáo Ánh Dương – Đống Đa", read.ShopName);
        Assert.Equal(new DateOnly(2027, 2, 28), read.IssuedOn);
        Assert.Equal(3, read.Seats);
        Assert.Equal(["7K2M-9QXA", "0000-0001"], read.Computers);
    }

    [Fact]
    public void Read_TakesAKeyBrokenByAChat()
    {
        var key = Sample().Sign(seller);
        var lines = key.ToLowerInvariant().Replace('0', 'o').Chunk(23).Select(part => new string(part));
        Assert.Equal(3, LicenseKey.Read("Khoá của xưởng:\n" + string.Join("\r\n ", lines), seller).Seats);
    }

    /// <summary>Every single letter counts: a changed name, seat count or signature must all be refused.</summary>
    [Fact]
    public void Read_RefusesAKeyWithAnyLetterChanged()
    {
        var key = Sample().Sign(seller);
        for (var at = "VN1-".Length; at < key.Length - 1; at++)
        {
            if (key[at] == '-')
                continue;
            var changed = key[..at] + (key[at] == 'A' ? 'B' : 'A') + key[(at + 1)..];
            Assert.Throws<LicenseException>(() => LicenseKey.Read(changed, seller));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("VN1-")]
    [InlineData("VN1-AAAAA-BBBBB")]
    [InlineData("xin chào")]
    public void Read_SaysWhatToDoAboutTextThatIsNoKey(string text)
    {
        var error = Assert.Throws<LicenseException>(() => LicenseKey.Read(text, seller));
        Assert.Contains("Chép lại", error.Message);
    }

    [Fact]
    public void Read_RefusesAnotherSellersKey()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Throws<LicenseException>(() => LicenseKey.Read(Sample().Sign(other), seller));
    }

    [Fact]
    public void Sign_RefusesAMistypedComputerCode() => Assert.Contains("7K2M-9QX", Assert.Throws<LicenseException>(
        () => (Sample() with { Computers = ["7K2M-9QX"] }).Sign(seller)).Message);

    [Fact]
    public void Sign_RefusesAnEmptyShopName() =>
        Assert.Throws<LicenseException>(() => (Sample() with { ShopName = "  " }).Sign(seller));

    [Fact]
    public void ComputerCode_IsShortAndTheSameEveryTime()
    {
        // Worked out apart from this code: the first 40 bits of the SHA-256 in base 32.
        const string code = "AV6W-GDYT";
        Assert.Equal(code, ComputerCode.Of("3f2504e0-4f89-11d3-9a0c-0305e82c3301"));
        Assert.Equal(code, ComputerCode.Of(" 3F2504E0-4F89-11D3-9A0C-0305E82C3301 "));
        Assert.NotEqual(code, ComputerCode.Of("3f2504e0-4f89-11d3-9a0c-0305e82c3302"));
        Assert.Equal(ComputerCode.Current(), ComputerCode.Current());
    }
}
