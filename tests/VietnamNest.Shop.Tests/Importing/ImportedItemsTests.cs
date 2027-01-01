using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Tests.Importing;

public class ImportedItemsTests
{
    [Fact]
    public void ToLaserItems_CountsEqualPiecesTogetherButNotMirrorImages()
    {
        var drawing = Sample.Import("repeats.dxf", new ImportSettings { RemoveFrame = true });
        var items = drawing.ToLaserItems("sat-3", 5);
        Assert.Equal([15, 5], items.Select(item => item.Quantity));
        Assert.Equal("repeats (1)", items[0].Name);
        Assert.All(items, item =>
        {
            Assert.Equal(Sample.Truth("repeats.dxf", "area"), item.Shape.Area, 0);
            Assert.Equal(0, item.Shape.MinX, 3);
            Assert.Equal(0, item.Shape.MinY, 3);
            Assert.Equal("repeats.dxf", item.SourceFile);
        });
    }

    [Fact]
    public void ToLaserItems_KeepsTurnedPiecesApartOnABrushedSheet()
    {
        var drawing = Sample.Import("repeats.dxf", new ImportSettings { RemoveFrame = true });
        Assert.Equal([2, 1, 1], drawing.ToLaserItems("inox-xuoc-1", mayTurn: false).Select(item => item.Quantity));
    }

    [Fact]
    public void ToLaserItems_MovesMarksWithTheirPiece()
    {
        var item = Assert.Single(Sample.Import("layers.dxf").ToLaserItems("sat-3"));
        var mark = Assert.Single(item.Marks);
        Assert.Equal(100, mark.Points[0].x, 6);
        Assert.Equal(20, mark.Points[0].y, 6);
        Assert.Equal("layers", item.Name);
    }

    [Fact]
    public void ToArtwork_ScalesToTheHeightWanted()
    {
        var drawing = Sample.Import("shapes.svg");
        var artwork = drawing.ToArtwork(600);
        Assert.Equal(7, artwork.Shapes.Count);
        Assert.Equal(600, artwork.HeightMm, 6);
        Assert.Equal(0, artwork.Shapes.Min(shape => shape.Min(path => path.Min(point => point.x))), 3);
        Assert.Equal(600, artwork.Shapes.Max(shape => shape.Max(path => path.Max(point => point.y))), 3);
        Assert.Equal(drawing.HeightMm, drawing.ToArtwork().HeightMm, 3);
    }

    [Theory]
    [InlineData("mặt bích inox304 3mm x10.dxf", "inox 304", MaterialFamily.Stainless, 3.0, 10)]
    [InlineData("Bản mã SS400 100x200x5 SL20.dwg", "thép", MaterialFamily.Steel, 5.0, 20)]
    [InlineData("chan_de_sat_3ly_15cai.dxf", "thép", MaterialFamily.Steel, 3.0, 15)]
    [InlineData("LOGO mica đỏ t5.ai", "mica", MaterialFamily.Acrylic, 5.0, null)]
    [InlineData("tấm inox gương 1.2mm.pdf", "inox gương", MaterialFamily.StainlessMirror, 1.2, null)]
    [InlineData("nắp nhôm 1,5mm x4.dxf", "nhôm", MaterialFamily.Aluminium, 1.5, 4)]
    [InlineData("lỗ phi 20mm thép 10ly.dxf", "thép", MaterialFamily.Steel, 10.0, null)]
    [InlineData("bảng hiệu 300x200mm.svg", null, null, null, null)]
    [InlineData("thang 12.2026 - lan 2.dxf", null, null, null, null)]
    public void FileNameHints_ReadsWhatCustomersPutInNames(string name, string? material, MaterialFamily? family,
        double? thickness, int? quantity)
    {
        var hints = FileNameHints.Read(name);
        Assert.Equal(material, hints.Material);
        Assert.Equal(family, hints.Family);
        Assert.Equal(thickness, hints.ThicknessMm);
        Assert.Equal(quantity, hints.Quantity);
    }
}
