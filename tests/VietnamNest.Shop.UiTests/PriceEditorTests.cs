using OpenNest.Product.Pages;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.UiTests;

public sealed class PriceEditorTests
{
    private readonly PriceEditor editor = new(SamplePrices.Create());

    [Fact]
    public void Type_Changes_Only_The_Named_Price()
    {
        var at = editor.Sheet.Lines.Single(line => line.Id == "mica-sua-3/0");
        Assert.Equal("892.000", at.Cells[4].Text);
        Assert.Null(editor.Type(at.Id, 4, "1tr"));
        Assert.Equal(1_000_000, editor.Draft.Material("mica-sua-3")!.Sizes[0].PriceVnd);
        Assert.Equal("1.000.000", editor.Line(at.Id)!.Cells[6].Text);
        var others = editor.Draft.Materials.Where(material => material.Id != "mica-sua-3");
        Assert.Equal(editor.Saved.Materials.Where(material => material.Id != "mica-sua-3"), others);
        Assert.True(editor.IsDirty);
        editor.Undo();
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Type_Keeps_The_Old_Price_When_The_Text_Makes_No_Sense()
    {
        Assert.NotNull(editor.Type("mica-sua-3/0", 4, "rẻ"));
        Assert.NotNull(editor.Type("mica-sua-3/0", 1, "-2"));
        Assert.NotNull(editor.Type("mica-sua-3/0", 0, " "));
        Assert.NotNull(editor.Type("mica-sua-3/0", 6, "5"));
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Sheets_Priced_By_Weight_Show_What_A_Sheet_Comes_To()
    {
        // 1250 x 2500 x 3 mm of steel at 7.85 g/cm3 weighs 73.59 kg, at 15,000 a kg.
        var line = editor.Sheet.Lines.Single(line => line.Id == "thep-3/0");
        Assert.Equal("", line.Cells[4].Text);
        Assert.Equal("1.103.906", line.Cells[6].Text);
    }

    [Theory]
    [InlineData(CustomerKind.Retail)]
    [InlineData(CustomerKind.Trade)]
    public void Signs_Edits_The_List_Of_The_Chosen_Customer(CustomerKind customer)
    {
        editor.Tab = PriceTab.Signs;
        editor.Customer = customer;
        Assert.Null(editor.Type("mica-sang-formex", 1, "3tr"));
        Assert.Null(editor.Type("mica-sang-formex/1", 6, "555k"));
        var (changed, other) = customer == CustomerKind.Trade
            ? (editor.Draft.TradeSigns, editor.Draft.RetailSigns)
            : (editor.Draft.RetailSigns, editor.Draft.TradeSigns);
        Assert.Equal(3_000_000, changed[0].PerSquareMeterVnd);
        Assert.Equal(555_000, changed[0].PerLetter[1].PriceVnd);
        Assert.DoesNotContain(other, list => list.PerSquareMeterVnd == 3_000_000);
    }

    /// <summary>The indoor 4 mm alu panel has no published price, the milky acrylic has.</summary>
    [Fact]
    public void Assumed_Sample_Numbers_Are_Marked_Until_They_Are_Typed_Over()
    {
        Assert.True(editor.Line("alu-trong-nha-4/0")!.Cells[4].IsGuess);
        Assert.False(editor.Line("mica-sua-3/0")!.Cells[4].IsGuess);
        Assert.Contains("ước chừng", editor.Sheet.Hint);
        Assert.Null(editor.Type("alu-trong-nha-4/0", 4, "530k"));
        Assert.False(editor.Line("alu-trong-nha-4/0")!.Cells[4].IsGuess);
        foreach (var tab in new[] { PriceTab.Work, PriceTab.Signs, PriceTab.Cutting, PriceTab.General })
        {
            editor.Tab = tab;
            Assert.Contains(editor.Sheet.Lines, line => line.Cells.Any(cell => cell.IsGuess));
        }

        var own = new PriceEditor(SamplePrices.Create() with { IsSample = false });
        Assert.DoesNotContain("ước chừng", own.Sheet.Hint);
    }

    [Fact]
    public void General_Tax_May_Be_Left_Blank()
    {
        editor.Tab = PriceTab.General;
        Assert.Null(editor.Type("Thuế GTGT", 1, ""));
        Assert.Null(editor.Draft.VatPercent);
        Assert.Null(editor.Type("Thuế GTGT", 1, "8"));
        Assert.Equal(8, editor.Draft.VatPercent);
        Assert.NotNull(editor.Type("Hao hụt tấm", 1, ""));
    }

    [Fact]
    public void Every_Table_Adds_And_Removes_The_Row_It_Names()
    {
        foreach (var (tab, _) in PriceSheets.Tabs)
        {
            editor.Tab = tab;
            Assert.All(editor.Sheet.Lines, line => Assert.Equal(editor.Sheet.Columns.Count, line.Cells.Count));
            Assert.Equal(editor.Sheet.Lines.Count, editor.Sheet.Lines.Select(line => line.Id).Distinct().Count());
            for (var i = 0; i < editor.Sheet.Additions.Count; i++)
            {
                var before = editor.Sheet.Lines.Count;
                var id = editor.Add(editor.Sheet.Additions[i]);
                Assert.Equal(before + 1, editor.Sheet.Lines.Count);
                editor.Remove(editor.Line(id)!);
                Assert.Equal(before, editor.Sheet.Lines.Count);
            }
        }
    }

    [Fact]
    public void AddMaterial_Gives_An_Id_No_Other_Has()
    {
        var size = new SheetSize(1220, 2440, 900_000);
        var (book, first) = PriceSheets.AddMaterial(editor.Draft, "Mica đỏ 3 mm", MaterialFamily.Acrylic, 3, size, 0);
        var (_, second) = PriceSheets.AddMaterial(book, "Mica đỏ 3 mm", MaterialFamily.Acrylic, 3, size, 0);
        Assert.NotEqual(first, second);
        Assert.Equal(1.19, book.Materials[^1].Density);
    }
}
