using System.Numerics;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>Draws a sign on a photo as it will look once it hangs there.</summary>
public static class MockupRenderer
{
    private const double SeenByNobody = 0.1;
    private const float UnlitGain = 1.7f;

    /// <summary>Before a true length is known, the sign takes this much of the frame.</summary>
    private const double UsualShareOfFrame = 0.8;

    /// <summary>
    /// The photo with the sign on it. The photo may be a smaller copy of the one the mockup was made on.
    /// Null when the corners make no wall, the sign is empty or it runs past the camera.
    /// </summary>
    public static PixelImage? Render(PixelImage photo, SignMockup mockup, SignBuild build, SignLook look,
        CancellationToken cancel = default)
    {
        if (ViewOf(mockup, build) is not { } whole)
            return null;
        var factor = photo.Width / (double)mockup.PhotoWidth;
        var view = whole.Scaled(factor);
        var scale = view.PixelsPerMm(mockup.CenterX * view.WidthMm, mockup.CenterY * view.HeightMm);
        var solid = SignSolid.Place(build, look, mockup, view, SeenByNobody / scale);
        if (!IsAhead(solid, view))
            return null;
        cancel.ThrowIfCancellationRequested();
        var frame = mockup.Frame.Map(p => p.Times(factor));
        var wall = mockup.HidesOldSign ? OldSignEraser.Erase(photo, frame) : photo;
        var measured = PhotoLight.Measure(photo, frame);
        var light = new WallLight(solid, look, mockup, scale);
        cancel.ThrowIfCancellationRequested();
        var night = mockup.IsNight ? new NightPhoto(photo, measured) : null;
        var ambient = (night?.Ambient ?? Vector3.One) * measured.White;
        // Without lamps of its own a sign still has to be made out in the dark.
        if (light.Lighting == Lighting.None)
            ambient *= UnlitGain;
        var shader = new SignShader(solid, look, view, light, measured.White, ambient, mockup.Sun);
        var covers = CoverMask.Of(mockup.Covers, photo, factor);
        cancel.ThrowIfCancellationRequested();
        return new MockupPainter(photo, wall, solid, view, light, shader, night, covers).Paint(cancel);
    }

    /// <summary>The wall of a mockup, also before its true size is known. Null when its corners make none.</summary>
    public static WallView? ViewOf(SignMockup mockup, SignBuild build)
    {
        if (build.Artwork.Glyphs.Count == 0)
            return null;
        var (width, _) = SignSolid.SizeOf(build);
        return WallView.Find(mockup, width / UsualShareOfFrame);
    }

    /// <summary>The corners of the sign on the photo, clockwise from the upper left.</summary>
    public static IReadOnlyList<PixelPoint> OutlineOf(SignMockup mockup, SignBuild build, WallView view)
    {
        var (width, height) = SignSolid.SizeOf(build);
        var (x, y) = (mockup.CenterX * view.WidthMm, mockup.CenterY * view.HeightMm);
        var (half, rise) = (width * mockup.Scale / 2, height * mockup.Scale / 2);
        return
        [
            view.Project(x - half, y + rise), view.Project(x + half, y + rise), view.Project(x + half, y - rise),
            view.Project(x - half, y - rise),
        ];
    }

    private static bool IsAhead(SignSolid solid, WallView view) =>
        solid.Bounds.AsPath().All(corner => view.IsAhead(corner.x, corner.y)
            && view.IsAhead(corner.x, corner.y, solid.Front));

    /// <summary>A sign's outer width and height in millimeters, its panel included.</summary>
    public static (double Width, double Height) SizeOf(SignBuild build) => SignSolid.SizeOf(build);
}
