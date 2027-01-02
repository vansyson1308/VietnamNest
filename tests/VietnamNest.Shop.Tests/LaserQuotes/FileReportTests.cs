using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Tests.Importing;

namespace VietnamNest.Shop.Tests.LaserQuotes;

public class FileReportTests
{
    [Fact]
    public void A_Broken_File_Says_What_Was_Mended_And_What_Is_Left()
    {
        var drawing = Sample.Import("broken.dxf");

        Assert.Contains(FileReport.Repairs(drawing), text => text.Contains("nét vẽ trùng"));
        Assert.Contains(FileReport.Repairs(drawing), text => text.Contains("Đã nối"));
        Assert.Contains(FileReport.Doubts(drawing), notice => notice.Text.Contains("Nét hở"));
        Assert.NotEmpty(drawing.Before);
    }

    [Fact]
    public void Joining_All_Gaps_Closes_What_Was_Left_Open()
    {
        var drawing = Sample.Import("broken.dxf");
        var gap = FileReport.JoinAllGaps(drawing)!.Value;

        var joined = Sample.Import("broken.dxf", new FileChoices { JoinGapMm = gap }.ToSettings());

        Assert.InRange(gap, 1.5, 1.6);
        Assert.Equal(drawing.Pieces.Count + 1, joined.Pieces.Count);
        Assert.Null(FileReport.JoinAllGaps(joined));
    }

    [Fact]
    public void Sizes_Show_What_An_Inch_Drawing_Would_Become()
    {
        var drawing = Sample.Import("inch.dxf");

        var sizes = FileReport.Sizes(drawing, new FileChoices());

        Assert.Equal(1, sizes[0].Factor);
        var likely = Assert.Single(sizes, size => size.IsLikely);
        Assert.Equal(25.4, likely.Factor);
        Assert.Equal(drawing.WidthMm * 25.4, likely.WidthMm, 6);
        Assert.NotEqual("", FileReport.SizeDoubt(drawing));

        var grown = Sample.Import("inch.dxf", new FileChoices { Scale = 25.4 }.ToSettings());
        Assert.Equal(likely.WidthMm, grown.WidthMm, 2);
        Assert.Equal("", FileReport.SizeDoubt(grown));
    }

    [Fact]
    public void Intake_Reads_Real_Files_And_Keeps_Going_Past_A_Bad_One()
    {
        using var bad = new TempFile(".dxf", "không phải bản vẽ");
        var desk = new LaserDesk(SamplePrices.Create());
        desk.AddFiles([Sample.PathOf("mặt bích inox304 3mm x10.dxf"), bad.Path, Sample.PathOf("repeats.dxf")]);
        var reads = new System.Collections.Concurrent.ConcurrentBag<ReadFile>();

        LaserIntake.Read(desk.Draft.Files, desk.Materials, reads.Add, CancellationToken.None);
        desk.Fill([.. reads]);

        Assert.Equal(3, reads.Count);
        Assert.Equal(10, desk.Draft.Files[0].Rows.Single().Quantity);
        Assert.NotEqual("", desk.Draft.Files[1].Fault);
        Assert.NotEmpty(desk.Draft.Files[2].Rows);
        Assert.All(desk.Draft.Files, file => Assert.False(file.IsReading));
    }

    [Fact]
    public void Intake_Stopped_Halfway_Reports_One_Stop()
    {
        var desk = new LaserDesk(SamplePrices.Create());
        desk.AddFiles(LaserIntake.FilesIn([Path.GetDirectoryName(Sample.PathOf("broken.dxf"))!]));
        using var stop = new CancellationTokenSource();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            LaserIntake.Read(desk.Draft.Files, desk.Materials, _ => stop.Cancel(), stop.Token));
    }

    [Fact]
    public void FilesIn_Looks_Through_Folders_But_Keeps_Odd_Files_Dropped_By_Hand()
    {
        var folder = Path.GetDirectoryName(Sample.PathOf("broken.dxf"))!;

        var files = LaserIntake.FilesIn([folder, "/x/anh.jpg"]);

        Assert.Contains(files, file => file.EndsWith("broken.dxf"));
        Assert.DoesNotContain(files, file => file.EndsWith(".json") || file.EndsWith(".py"));
        Assert.Equal("/x/anh.jpg", files[^1]);
    }
}
