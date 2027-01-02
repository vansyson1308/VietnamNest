using System.Numerics;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Mockups;

public class MockupRendererTests
{
    private static readonly Rgb Wall = new(150, 150, 150);

    private static readonly StreetPhoto Street =
        new(1600, 1200, new Vector3(-3000, 1600, 6500), 38, 17);

    private static PixelImage Draw(PixelImage photo, SignMockup mockup, SignBuild build, Rgb? face = null) =>
        MockupRenderer.Render(photo, mockup, build, MockupSamples.LookOf(build, face))!;

    /// <summary>The red of a bar, added up along a row, is as wide as the camera would see the true bar.</summary>
    [Fact]
    public void Render_Draws_The_Sign_At_Its_True_Size()
    {
        var build = MockupSamples.Build("cat-phang", 1000, ("-", Region.Rectangle(0, 0, 2400, 1000)));
        var mockup = MockupSamples.On(Street) with { Sun = Sunlight.Overcast };
        var drawn = Draw(MockupSamples.Plain(Street.Width, Street.Height, Wall), mockup, build);
        const double front = 2;
        var (left, right, foot, top) = (2250 - 1200.0, 2250 + 1200.0, 3750 - 500.0, 3750 + 500.0);
        foreach (var height in new[] { 0.3, 0.5, 0.7 })
        {
            var y = foot + height * (top - foot);
            var row = (int)Street.Project(2250, y, front).Y;
            var (from, to) = (EdgeAt(left, row), EdgeAt(right, row));
            var width = Enumerable.Range(0, drawn.Width).Sum(x => RednessAt(drawn, x, row));
            Assert.InRange(width, to - from - 0.6, to - from + 0.6);
            // The same in millimeters is well within one percent.
            Assert.InRange(width / (to - from), 0.99, 1.01);
        }

        double EdgeAt(double x, int row)
        {
            var (a, b) = (Street.Project(x, foot, front), Street.Project(x, top, front));
            return a.X + (row + 0.5 - a.Y) / (b.Y - a.Y) * (b.X - a.X);
        }
    }

    [Fact]
    public void Render_Lets_No_Wall_Through_Between_Faces_And_Sides()
    {
        // On a pure green wall any gap would show as green inside the letter.
        // Their middle rows cross only steep edges, straight ones and the many small flats of the round.
        var build = MockupSamples.Build("ton-khong-den", 700, ("I", SignSamplesI(700)),
            ("O", Signs.SignSamples.O(700)), ("I", SignSamplesI(700)));
        var mockup = MockupSamples.On(Street) with { Sun = Sunlight.Overcast };
        var photo = MockupSamples.Plain(Street.Width, Street.Height, new Rgb(0, 255, 0));
        var drawn = Draw(photo, mockup, build, new Rgb(250, 20, 250));
        // Shaded wall is still nothing but green.
        var gaps = 0;
        var row = (int)Street.Project(2250, 3750).Y;
        foreach (var y in Enumerable.Range(row - 20, 40))
        {
            var solid = Enumerable.Range(0, drawn.Width).Where(x => !IsGreen(drawn, x, y)).ToList();
            foreach (var run in Runs(solid).Where(run => run.Count > 6))
                gaps += run.Skip(2).SkipLast(2).Count(x => GreenShareAt(drawn, x, y) > 0.12);
        }
        Assert.Equal(0, gaps);

        static List<List<int>> Runs(List<int> numbers) => numbers.Select((number, i) => (number, Key: number - i))
            .GroupBy(item => item.Key).Select(group => group.Select(item => item.number).ToList()).ToList();
    }

    [Fact]
    public void Render_Changes_Nothing_Away_From_The_Sign_By_Day()
    {
        var photo = Street.Take();
        var drawn = Draw(photo, MockupSamples.On(Street), MockupSamples.Word("mica-sang-nhom"));
        Assert.True(photo.Pixels.AsSpan(photo.Pixels.Length * 7 / 8).SequenceEqual(
            drawn.Pixels.AsSpan(photo.Pixels.Length * 7 / 8)));
        Assert.False(photo.Pixels.AsSpan().SequenceEqual(drawn.Pixels));
    }

    [Fact]
    public void Render_Casts_A_Shadow_Away_From_The_Sun()
    {
        var build = MockupSamples.Build("ton-khong-den", 600, ("I", SignSamplesI(600)));
        var photo = MockupSamples.Plain(1600, 1200, Wall);
        var straight = new StreetPhoto(1600, 1200, new Vector3(2250, 3700, 7000), 0, 0);
        var mockup = MockupSamples.On(straight);
        var fromLeft = Draw(photo, mockup with { Sun = Sunlight.FromLeft }, build);
        var fromRight = Draw(photo, mockup with { Sun = Sunlight.FromRight }, build);
        var (atLeft, atRight) = (straight.Project(2250 - 60 - 22, 3700), straight.Project(2250 + 60 + 22, 3700));
        Assert.True(Shine(fromLeft, atRight) < 0.75 * Shine(fromLeft, atLeft));
        Assert.True(Shine(fromRight, atLeft) < 0.75 * Shine(fromRight, atRight));
    }

    [Fact]
    public void Render_Lights_Faces_At_Night_And_Darkens_The_Rest()
    {
        var photo = Street.Take();
        var mockup = MockupSamples.On(Street) with { IsNight = true };
        var build = MockupSamples.Build("mica-sang-nhom", 800, ("I", SignSamplesI(800)));
        var drawn = Draw(photo, mockup, build, new Rgb(250, 250, 246));
        var far = Street.Project(400, 1200);
        Assert.True(Shine(drawn, far) < 0.6 * Shine(photo, far));
        var face = Shine(drawn, Street.Project(2250, 3750, 80));
        Assert.True(face > 215, $"face {face}");
        // The sky does not stay a bright hole in the night.
        Assert.True(Shine(drawn, new PixelPoint(drawn.Width - 20, 12)) < 70);
    }

    /// <summary>A slanting roof, a pale wall nearly as bright as the sky, and a cable right across.</summary>
    [Fact]
    public void Render_Tells_The_Night_Sky_From_A_Pale_House()
    {
        var photo = MockupSamples.Plain(800, 600, new Rgb(175, 196, 198));
        var sky = MockupSamples.Plain(1, 1, new Rgb(188, 214, 242)).Pixels;
        var cable = MockupSamples.Plain(1, 1, new Rgb(40, 40, 40)).Pixels;
        for (var x = 0; x < 800; x++)
        {
            for (var y = 0; y < 200 + x * 0.3; y++)
                (y is >= 100 and < 103 ? cable : sky).CopyTo(photo.Pixels, (y * 800 + x) * 4);
        }
        var mockup = MockupSamples.On(new StreetPhoto(800, 600, new Vector3(2250, 1600, 9000), 0, 0)) with
        {
            IsNight = true,
            CenterY = -1,
        };
        var drawn = Draw(photo, mockup, MockupSamples.Build("ton-khong-den", 100, ("I", SignSamplesI(100))));
        // One row, close to the roof line and far from it.
        Assert.InRange(Shine(drawn, new PixelPoint(440, 340)) - Shine(drawn, new PixelPoint(20, 340)), -2, 2);
        Assert.InRange(Shine(drawn, new PixelPoint(20, 340)) - Shine(drawn, new PixelPoint(700, 340)), 8, 60);
        Assert.InRange(Shine(drawn, new PixelPoint(490, 340)) - Shine(drawn, new PixelPoint(700, 340)), -3, 3);
        Assert.InRange(Shine(drawn, new PixelPoint(300, 120)) - Shine(drawn, new PixelPoint(300, 85)), -4, 4);
    }

    [Fact]
    public void Render_Throws_A_Halo_That_Fades_Along_The_Wall()
    {
        var straight = new StreetPhoto(1600, 1200, new Vector3(2250, 3700, 7000), 0, 0);
        var build = MockupSamples.Build("inox-hat-chan", 600, ("I", SignSamplesI(600)));
        var drawn = Draw(MockupSamples.Plain(1600, 1200, Wall), MockupSamples.On(straight) with { IsNight = true },
            build, new Rgb(188, 193, 198));
        var glow = new[] { 15, 60, 150, 400 }
            .Select(away => Shine(drawn, straight.Project(2250 + 60 + away, 3700))).ToList();
        Assert.Equal(glow.OrderDescending(), glow);
        Assert.True(glow[0] > 2 * glow[3], string.Join(", ", glow));
        // The closed metal face stays darker than the light around it.
        Assert.True(Shine(drawn, straight.Project(2250, 3700, 80)) < glow[0]);
    }

    [Fact]
    public void Render_Keeps_A_Brushed_Cable_In_Front()
    {
        var photo = Street.Take();
        var build = MockupSamples.Build("alu-khoet", 500, ("L", SignSampleL(500)));
        var bare = Draw(photo, MockupSamples.On(Street), build);
        // From where the camera stands, this piece of the cable crosses the middle of the panel.
        var cable = Enumerable.Range(-9, 19).Select(i => Street.CableAt(473 + i * 50)).ToList();
        var mockup = MockupSamples.On(Street) with { Covers = [new CoverStroke(cable, 14, false)] };
        var brushed = Draw(photo, mockup, build);
        var on = cable[9];
        Assert.True(Shine(photo, on) < 70, "the sample must be on the cable");
        Assert.True(Shine(bare, on) > 110);
        Assert.InRange(Shine(brushed, on) - Shine(photo, on), -12, 25);
        // Wall under the brush but beside the cable does not come through.
        var beside = on with { Y = on.Y + 9 };
        Assert.InRange(Shine(brushed, beside) - Shine(bare, beside), -12, 12);
    }

    [Fact]
    public void Render_Paints_Plain_Wall_Over_An_Old_Sign()
    {
        var straight = new StreetPhoto(1600, 1200, new Vector3(2250, 3700, 7000), 0, 0);
        var photo = MockupSamples.Plain(1600, 1200, Wall);
        var old = new PixelImage(1, 1);
        foreach (var (x, y) in from x in Enumerable.Range(0, 60) from y in Enumerable.Range(0, 60) select (x, y))
        {
            var at = straight.Project(1000 + x * 4, 3600 + y * 4);
            var i = ((int)at.Y * 1600 + (int)at.X) * 4;
            old.Pixels.CopyTo(photo.Pixels, i);
        }
        var build = MockupSamples.Build("cat-phang", 200, ("I", SignSamplesI(200)));
        var place = straight.Project(1100, 3700);
        var mockup = MockupSamples.On(straight) with { CenterX = 0.8 };
        Assert.True(Shine(Draw(photo, mockup, build), place) < 10);
        Assert.InRange(Shine(Draw(photo, mockup with { HidesOldSign = true }, build), place), 140, 160);
    }

    [Fact]
    public void Render_Works_On_A_Smaller_Copy_Of_The_Photo()
    {
        var photo = Street.Take();
        var (mockup, build) = (MockupSamples.On(Street), MockupSamples.Word("mica-sang-formex", 700));
        var whole = Draw(photo, mockup, build).Shrink(400);
        var small = Draw(photo.Shrink(400), mockup, build);
        Assert.Equal((whole.Width, whole.Height), (small.Width, small.Height));
        var off = whole.Pixels.Zip(small.Pixels, (a, b) => Math.Abs(a - b)).Average();
        Assert.InRange(off, 0, 1.5);
    }

    [Fact]
    public void Render_Gives_Nothing_Without_A_Wall_Or_A_Sign()
    {
        var photo = MockupSamples.Plain(Street.Width, Street.Height, Wall);
        var (mockup, build) = (MockupSamples.On(Street), MockupSamples.Word("cat-phang"));
        var look = MockupSamples.LookOf(build);
        var flat = mockup with { Frame = new WallFrame(default, default, default, default) };
        Assert.Null(MockupRenderer.Render(photo, flat, build, look));
        Assert.Null(MockupRenderer.Render(photo, mockup, build with { Artwork = new SignArtwork([]) }, look));
        // Pushed along the wall until it is beside the camera.
        Assert.Null(MockupRenderer.Render(photo, mockup with { CenterX = -4 }, build, look));
        Assert.Throws<OperationCanceledException>(() =>
            MockupRenderer.Render(photo, mockup, build, look, new CancellationToken(canceled: true)));
    }

    [Theory]
    [InlineData("mica-sang-formex")]
    [InlineData("mica-sang-nhom")]
    [InlineData("inox-mat-mica")]
    [InlineData("inox-hat-chan")]
    [InlineData("ton-khong-den")]
    [InlineData("mica-formex")]
    [InlineData("alu-khoet")]
    [InlineData("cat-phang")]
    public void Render_Draws_Every_Kind_Of_Sign_Day_And_Night(string kind)
    {
        var photo = MockupSamples.Plain(Street.Width / 2, Street.Height / 2, Wall);
        var build = MockupSamples.Word(kind, 600);
        foreach (var isNight in new[] { false, true })
        {
            var drawn = Draw(photo, MockupSamples.On(Street) with { IsNight = isNight }, build);
            var changed = Enumerable.Range(0, photo.Pixels.Length / 4)
                .Count(i => Math.Abs(photo.Pixels[i * 4 + 1] - drawn.Pixels[i * 4 + 1]) > 20);
            Assert.InRange(changed, 2000, photo.Width * photo.Height);
        }
    }

    [Fact]
    public void By_Makes_The_Order_As_Large_As_On_The_Photo()
    {
        var spec = new SignSpec
        {
            Construction = SignConstructions.Defaults()[0],
            Lines = [new SignLine { Text = "AN", CapHeightMm = 500, LetterSpacingMm = 10, GapBelowMm = 80 },
                new SignLine { Text = "Trà", CapHeightMm = 251 }],
            Panel = new PanelSpec(3000, 900, "alu-3"),
            ReturnDepthMm = 60,
        };
        var larger = SignResize.By(spec, 1.2);
        Assert.Equal([600, 301], larger.Lines.Select(line => line.CapHeightMm));
        Assert.Equal((12, 96), (larger.Lines[0].LetterSpacingMm, larger.Lines[0].GapBelowMm));
        Assert.Equal(new PanelSpec(3600, 1080, "alu-3"), larger.Panel);
        Assert.Equal(60, larger.ReturnDepthMm);
        Assert.Throws<ArgumentOutOfRangeException>(() => SignResize.By(spec, 0));
    }

    private static Region SignSamplesI(double height) => Signs.SignSamples.I(height);

    private static Region SignSampleL(double height) => Signs.SignSamples.L(height);

    private static double Shine(PixelImage image, PixelPoint at) =>
        MockupSamples.Brightness(MockupSamples.At(image, at));

    /// <summary>From 0 on the gray wall to 1 on the red sheet, in amounts of light, which add up.</summary>
    private static double RednessAt(PixelImage image, int x, int row)
    {
        var share = Redness(MockupSamples.At(image, new PixelPoint(x, row)))
            / Redness(MockupSamples.At(image, Street.Project(2250, 3750, 2)));
        // A shade on the wall is a little blue, which is not the sheet's doing.
        return share < 0.04 ? 0 : Math.Min(1, share);

        static double Redness(Rgb color) => Math.Pow(color.R / 255.0, 2.2) - Math.Pow(color.G / 255.0, 2.2);
    }

    private static bool IsGreen(PixelImage image, int x, int y) => GreenShareAt(image, x, y) > 0.97;

    private static double GreenShareAt(PixelImage image, int x, int y)
    {
        var color = MockupSamples.At(image, new PixelPoint(x, y));
        return (color.G - Math.Max(color.R, color.B)) / Math.Max(1.0, color.G);
    }
}
