using System.Numerics;
using VietnamNest.Shop.Mockups;
using Xunit.Abstractions;

namespace VietnamNest.Shop.Tests.Mockups;

/// <summary>Measures photos of a street whose camera is known, by the four corners and one length alone.</summary>
public class WallViewTests(ITestOutputHelper output)
{
    private static readonly (double X, double Y)[] Places =
        [(200, 3100), (4300, 4400), (0, 0), (4500, 2900), (750, 5900), (1950, 8300), (2250, 3700), (-400, 2000)];

    private static IEnumerable<StreetPhoto> Cameras()
    {
        yield return StreetPhoto.Usual();
        // Square on, then from both sides, near and far, crooked, with other lenses, upright photos.
        yield return new StreetPhoto(4000, 3000, new Vector3(2250, 1600, 9000), 0, 0);
        yield return new StreetPhoto(4000, 3000, new Vector3(2250, 1600, 7000), 0, 18);
        yield return new StreetPhoto(3000, 4000, new Vector3(7800, 1500, 6000), -42, 12, 2);
        yield return new StreetPhoto(1600, 1200, new Vector3(-3500, 1700, 5000), 48, 20, -3);
        yield return new StreetPhoto(4000, 2250, new Vector3(1200, 9000, 12000), 5, -20, 1, 50);
        yield return new StreetPhoto(4000, 3000, new Vector3(4200, 1400, 5200), -20, 22, 0, 15);
    }

    [Fact]
    public void Project_Puts_Points_Where_The_Camera_Saw_Them()
    {
        var worst = (Wall: 0.0, Out: 0.0);
        foreach (var photo in Cameras())
        {
            var view = WallView.Find(MockupSamples.On(photo, photo.Focal35Mm), 1)!;
            foreach (var (x, y) in Places)
            {
                worst.Wall = Math.Max(worst.Wall, photo.Project(x, y).DistanceTo(view.Project(x - 200, y - 3100)));
                // Letters stand out of the wall, where four corners alone say nothing.
                worst.Out = Math.Max(worst.Out,
                    photo.Project(x, y, 150).DistanceTo(view.Project(x - 200, y - 3100, 150)));
            }
        }
        output.WriteLine($"farthest off: {worst.Wall:0.000} px on the wall, {worst.Out:0.000} px 150 mm out of it");
        Assert.InRange(worst.Wall, 0, 0.5);
        Assert.InRange(worst.Out, 0, 0.5);
    }

    [Fact]
    public void Measure_Is_Within_One_Percent_Of_The_True_Size()
    {
        foreach (var photo in Cameras())
        {
            var view = WallView.Find(MockupSamples.On(photo, photo.Focal35Mm), 1)!;
            Assert.True(view.IsToScale);
            AssertNear(1300, view.HeightMm, 0.01);
            AssertNear(4100, view.WidthMm, 0.01);
            AssertNear(1200, view.Measure(photo.Project(750, 5900), photo.Project(1950, 5900)), 0.01);
            AssertNear(2400, view.Measure(photo.Project(750, 5900), photo.Project(750, 8300)), 0.01);
        }
    }

    [Fact]
    public void Find_Reads_The_Lens_From_The_Corners_When_The_Phone_Did_Not_Write_It()
    {
        foreach (var focal in new[] { 20, 26, 50.0 })
        {
            var photo = new StreetPhoto(4000, 3000, new Vector3(-3500, 1600, 5000), 45, 24, 0, focal);
            var mockup = MockupSamples.On(photo, null) with { Frame = photo.FrameOf(0, 2900, 4500, 8300) };
            var view = WallView.Find(mockup, 1)!;
            AssertNear(5400, view.HeightMm, 0.01);
            AssertNear(4500, view.WidthMm, 0.01);
        }
    }

    /// <summary>A photo sent over Zalo has lost its notes, and a shop front seldom shows its own lens.</summary>
    [Fact]
    public void Find_Comes_Close_With_A_Usual_Phone_When_Nothing_Tells_The_Lens()
    {
        foreach (var focal in new[] { 23, 26, 29.0 })
        {
            var photo = new StreetPhoto(2016, 1512, new Vector3(-900, 1600, 8600), 19, 14, 0, focal);
            var view = WallView.Find(MockupSamples.On(photo, null), 1)!;
            output.WriteLine($"{focal} mm lens: height {view.HeightMm:0} of 1300, width {view.WidthMm:0} of 4100");
            AssertNear(1300, view.HeightMm, 0.03);
            AssertNear(4100, view.WidthMm, 0.01);
        }
    }

    [Fact]
    public void AspectWith_Puts_A_Wrong_Lens_Right()
    {
        var photo = new StreetPhoto(4000, 3000, new Vector3(-3500, 1700, 5000), 45, 10);
        var wrong = MockupSamples.On(photo, 70);
        var before = WallView.Find(wrong, 1)!;
        Assert.True(Math.Abs(before.HeightMm / 1300 - 1) > 0.03);
        var after = WallView.Find(wrong with { FrameAspect = before.AspectWith(wrong.Ruler, 1300) }, 1)!;
        AssertNear(1300, after.HeightMm, 0.01);
        AssertNear(4100, after.WidthMm, 0.01);

        var upright = wrong with
        {
            Ruler = new KnownLength(photo.Project(750, 3100), photo.Project(750, 4400), 1300),
        };
        var view = WallView.Find(upright, 1)!;
        Assert.False(view.IsLevel(upright.Ruler));
        var turned = WallView.Find(upright with { FrameAspect = view.AspectWith(upright.Ruler, 4100) }, 1)!;
        AssertNear(1300, turned.HeightMm, 0.01);
        AssertNear(4100, turned.WidthMm, 0.01);
    }

    [Fact]
    public void Find_Assumes_A_Width_Until_A_Length_Is_Known()
    {
        var mockup = MockupSamples.On(StreetPhoto.Usual());
        var view = WallView.Find(mockup with { Ruler = mockup.Ruler with { LengthMm = null } }, 5000)!;
        Assert.False(view.IsToScale);
        Assert.Equal(5000, view.WidthMm, 6);
    }

    [Fact]
    public void Find_Refuses_Corners_That_Make_No_Wall()
    {
        var mockup = MockupSamples.On(StreetPhoto.Usual());
        var frame = mockup.Frame;
        Assert.True(frame.IsUsable);
        foreach (var broken in new[]
        {
            new WallFrame(frame.TopRight, frame.TopLeft, frame.BottomRight, frame.BottomLeft),
            frame.WithCorner(2, frame.TopLeft), frame with { BottomLeft = frame.TopRight },
            new WallFrame(default, default, default, default),
        })
        {
            Assert.False(broken.IsUsable);
            Assert.Null(WallView.Find(mockup with { Frame = broken }, 1000));
        }
    }

    [Fact]
    public void For_Tilts_The_First_Frame_Like_The_House()
    {
        foreach (var eye in new[] { new Vector3(-900, 1600, 8600), new Vector3(6500, 1600, 7500) })
        {
            var photo = new StreetPhoto(1400, 1050, eye, eye.X < 0 ? 19 : -28, 14);
            var guess = FrameGuess.For(photo.Take());
            Assert.True(guess.IsUsable);
            // How a ledge through the same place would run.
            var wall = WallView.Find(MockupSamples.On(photo), 1)!;
            foreach (var (from, to) in new[] { (guess.TopLeft, guess.TopRight), (guess.BottomLeft, guess.BottomRight) })
            {
                var (x, y) = wall.ToWall(from);
                var (guessed, truth) = (Slope(from, to), Slope(from, wall.Project(x + 3000, y)));
                output.WriteLine($"edge tilted {guessed:0.0}°, a ledge there {truth:0.0}°");
                Assert.InRange(guessed - truth, -3, 3);
            }
        }

        static double Slope(PixelPoint a, PixelPoint b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
    }

    [Fact]
    public void For_Gives_A_Straight_Frame_On_An_Empty_Photo()
    {
        var frame = FrameGuess.For(MockupSamples.Plain(300, 200, MockupSamples.Gray));
        Assert.True(frame.IsUsable);
        Assert.Equal(frame.TopLeft.Y, frame.TopRight.Y);
        Assert.Equal(frame.TopLeft.X, frame.BottomLeft.X);
    }

    private static void AssertNear(double expected, double actual, double share) =>
        Assert.InRange(actual, expected * (1 - share), expected * (1 + share));
}
