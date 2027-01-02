using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Tests.LaserQuotes;

public class MaterialChoicesTests
{
    private static readonly MaterialChoices Materials = new(SamplePrices.Create());

    [Fact]
    public void Every_Sheet_Can_Be_Reached_By_Kind_And_Thickness()
    {
        foreach (var material in SamplePrices.Create().Materials)
            Assert.Equal(material.Id, Materials.Find(Materials.KindOf(material.Id), material.ThicknessMm)?.Id);
    }

    [Fact]
    public void Kinds_Leave_The_Thickness_Out_And_List_It_Thinnest_First()
    {
        Assert.Contains("Mica trong", Materials.Kinds);
        Assert.Contains("Thép SS400", Materials.Kinds);
        Assert.Equal([1.8, 2, 2.8, 3, 4, 5, 8, 10, 15, 20],
            Materials.Of("Mica trong").Select(sheet => sheet.ThicknessMm));
    }

    [Fact]
    public void Find_Never_Rounds_To_A_Neighbor()
    {
        Assert.Null(Materials.Find("Mica trong", 2.9));
        Assert.Equal("mica-trong-2.8", Materials.Find("Mica trong", 2.8)?.Id);
    }

    [Theory]
    [InlineData("mat bich inox304 3mm x10.dxf", "inox-304-2b-3")]
    [InlineData("nap inox 201 2mm.dxf", "inox-201-2")]
    [InlineData("Mica trong 5mm hộp.svg", "mica-trong-5")]
    [InlineData("logo mica màu 3mm.ai", "mica-mau-3")]
    [InlineData("ke goc thep 5mm sl20.dxf", "thep-5")]
    public void Guess_Reads_The_Sheet_From_The_File_Name(string name, string expected)
    {
        var guess = Materials.Guess(name);

        Assert.Equal(expected, guess.Material?.Id);
        Assert.Equal("", guess.Missing);
    }

    [Fact]
    public void Guess_Says_What_The_Price_Book_Lacks()
    {
        var guess = Materials.Guess("de thep 7mm.dxf");

        Assert.Null(guess.Material);
        Assert.Equal(7, guess.ThicknessMm);
        Assert.Equal("thép 7 mm", guess.Missing);
    }

    [Fact]
    public void Guess_Keeps_The_Thickness_When_The_Name_Has_No_Material()
    {
        var guess = Materials.Guess("bản mã 8mm.dxf");

        Assert.Null(guess.Kind);
        Assert.Equal(8, guess.ThicknessMm);
    }

    [Fact]
    public void Sheets_That_Differ_Only_By_Color_Keep_Their_Full_Names()
    {
        var red = SamplePrices.Create().Materials[0] with { Id = "do", Name = "Mica Đài Loan đỏ" };
        var choices = new MaterialChoices(new PriceBook
        {
            Materials = [red, red with { Id = "xanh", Name = "Mica Đài Loan đỏ 3 mm", ThicknessMm = 3 },
                red with { Id = "khac", Name = "Mica Đài Loan đỏ 3 ly", ThicknessMm = 3 }],
        });

        foreach (var id in new[] { "do", "xanh", "khac" })
            Assert.Contains(choices.Of(choices.KindOf(id)), sheet => sheet.Id == id);
        Assert.Equal(3, choices.Kinds.Count);
    }
}
