using System.Numerics;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>Puts the wall, the sign and its light together, pixel by pixel.</summary>
internal sealed class MockupPainter
{
    private const int RowsAtOnce = 16;
    private const double GlareColumns = 420;
    private const float ShadowIsBlue = 0.10f;

    private readonly PixelImage photo;
    private readonly PixelImage wall;
    private readonly SignSolid solid;
    private readonly WallLight light;
    private readonly SignShader shader;
    private readonly NightPhoto? night;
    private readonly CoverMask? covers;
    private readonly IReadOnlyList<(SideWall Wall, int Surface)> walls;
    private readonly ScreenEdge[][] wallEdges;
    private readonly Vector3[] wallNearness;
    private readonly ScreenEdge[][] fronts;
    private readonly ScreenEdge[][] insets;
    private readonly ScreenEdge[] panel;
    private readonly WallRaster? glare;
    private readonly PixelBox signBox;
    private readonly PixelBox lightBox;
    private readonly int firstPanelWall;
    private readonly int panelSurface;

    /// <param name="wall">The photo, without an old sign when that is hidden.</param>
    public MockupPainter(PixelImage photo, PixelImage wall, SignSolid solid, WallView view, WallLight light,
        SignShader shader, NightPhoto? night, CoverMask? covers)
    {
        (this.photo, this.wall, this.solid, this.light) = (photo, wall, solid, light);
        (this.shader, this.night, this.covers) = (shader, night, covers);
        var count = solid.Fronts.Count;
        panelSurface = 1 + 2 * count;
        firstPanelWall = panelSurface + 1;
        var eye = view.Eye;
        walls = solid.PanelSides.Concat(solid.Sides).Select((side, i) => (side, firstPanelWall + i))
            .Where(item => IsSeen(item.side, eye)).ToList();
        wallEdges = walls.Select(item => EdgesOf(item.Wall, view)).ToArray();
        wallNearness = walls.Select(item => NearnessOf(item.Wall, view)).ToArray();
        fronts = solid.Fronts.Select(front => EdgesOf(front, view, solid.Front)).ToArray();
        insets = solid.Insets.Select(inset => EdgesOf(inset, view, solid.Front)).ToArray();
        panel = solid.Panel is { } box ? EdgesOf([box.AsPath()], view, solid.PanelFront) : [];
        signBox = PixelBox.Around(fronts.Append(panel).Concat(wallEdges).SelectMany(edges => edges), photo);
        lightBox = BoxOf(light.Area, view);
        glare = light.Lighting == Lighting.None ? null : GlareOf(view);
    }

    public PixelImage Paint(CancellationToken cancel)
    {
        var result = new PixelImage(photo.Width, photo.Height);
        var bands = (photo.Height + RowsAtOnce - 1) / RowsAtOnce;
        Parallel.For(0, bands, new ParallelOptions { CancellationToken = cancel },
            () => signBox.IsEmpty ? null : new SampleGrid(signBox.Left, signBox.Width, RowsAtOnce),
            (band, _, grid) =>
            {
                PaintBand(result, band * RowsAtOnce, grid);
                return grid;
            }, _ => { });
        return result;
    }

    private void PaintBand(PixelImage result, int top, SampleGrid? grid)
    {
        var bottom = Math.Min(photo.Height, top + RowsAtOnce);
        var hasSign = grid is not null && top < signBox.Bottom && bottom > signBox.Top;
        if (hasSign)
            FillSurfaces(grid!, top, bottom);
        for (var y = top; y < bottom; y++)
        {
            var (left, right) = night is not null || glare is not null ? (0, photo.Width)
                : y >= lightBox.Top && y < lightBox.Bottom ? (lightBox.Left, lightBox.Right) : (0, 0);
            CopyRest(result, y, left, right);
            for (var x = left; x < right; x++)
                Tones.Write(result.Pixels, result.At(x, y), ColorAt(x, y, hasSign ? grid : null, top));
        }
    }

    /// <summary>Pixels the sign does not change stay as they are, to the bit.</summary>
    private void CopyRest(PixelImage result, int y, int left, int right)
    {
        var (start, end) = (photo.At(0, y), photo.At(0, y) + photo.Stride);
        var (from, to) = (photo.At(left, y), photo.At(right, y));
        if (from == to)
        {
            wall.Pixels.AsSpan(start, photo.Stride).CopyTo(result.Pixels.AsSpan(start));
            return;
        }
        wall.Pixels.AsSpan(start, from - start).CopyTo(result.Pixels.AsSpan(start));
        wall.Pixels.AsSpan(to, end - to).CopyTo(result.Pixels.AsSpan(to));
    }

    private Vector3 ColorAt(int x, int y, SampleGrid? grid, int top)
    {
        var kept = covers?.At(x, y) ?? 0;
        var color = kept >= 1 ? Vector3.Zero : BehindAt(x, y);
        if (kept < 1 && grid is not null && signBox.Holds(x, y))
            color = SignAt(x, y, grid, top, color);
        if (kept > 0)
            color = Vector3.Lerp(color, Graded(photo, x, y), kept);
        if (glare is not null)
            color += light.LampColor * glare.At(x + 0.5f, y + 0.5f);
        return night is null ? color : Tones.SoftClip(color);
    }

    private Vector3 Graded(PixelImage image, int x, int y)
    {
        var color = Tones.Read(image.Pixels, image.At(x, y));
        return night?.At(color, x, y) ?? color;
    }

    /// <summary>The wall with the sign's shade and light on it.</summary>
    private Vector3 BehindAt(int x, int y)
    {
        var color = Graded(wall, x, y);
        if (!lightBox.Holds(x, y) || shader.Meet(shader.Ray(x + 0.5f, y + 0.5f), 0) is not { } at)
            return color;
        var shade = Math.Min(0.9f, light.ShadeOnWall(at.X, at.Y));
        if (shade > 0)
            color *= new Vector3(1 - shade, 1 - shade * (1 - ShadowIsBlue / 2), 1 - shade * (1 - ShadowIsBlue));
        var glow = light.GlowAt(at.X, at.Y);
        // The wall gives back the lamp's light in its own color, so bricks and joints show in the glow.
        return glow == Vector3.Zero ? color : color + Tones.Read(wall.Pixels, wall.At(x, y)) * glow;
    }

    private Vector3 SignAt(int x, int y, SampleGrid grid, int top, Vector3 behind)
    {
        var ray = shader.Ray(x + 0.5f, y + 0.5f);
        if (grid.IsEven(x, y - top, out var only))
            return only == SampleGrid.Empty ? behind : Shade(only, ray);
        const int count = SampleGrid.Lines * SampleGrid.PerLine;
        var sum = Vector3.Zero;
        Span<int> seen = stackalloc int[count];
        for (var i = 0; i < count; i++)
            seen[i] = grid.At(x, y - top, i);
        seen.Sort();
        for (var i = 0; i < count;)
        {
            var end = i + 1;
            while (end < count && seen[end] == seen[i])
                end++;
            sum += (seen[i] == SampleGrid.Empty ? behind : Shade(seen[i], ray)) * (end - i);
            i = end;
        }
        return sum / count;
    }

    private Vector3 Shade(int surface, Vector3 ray)
    {
        var count = solid.Fronts.Count;
        if (surface <= count)
            return shader.Front(ray, surface - 1, isInset: false);
        if (surface < panelSurface)
            return shader.Front(ray, surface - 1 - count, isInset: true);
        if (surface == panelSurface)
            return shader.Panel(ray);
        var at = surface - firstPanelWall;
        var panelWalls = solid.PanelSides.Count;
        return shader.Side(ray, at < panelWalls ? solid.PanelSides[at] : solid.Sides[at - panelWalls]);
    }

    /// <summary>From the back to the front; only sides can hide each other.</summary>
    private void FillSurfaces(SampleGrid grid, int top, int bottom)
    {
        grid.Start(top);
        var firstLetterWall = firstPanelWall + solid.PanelSides.Count;
        var isPanelDone = panel.Length == 0;
        for (var i = 0; i < walls.Count; i++)
        {
            if (!isPanelDone && walls[i].Surface >= firstLetterWall)
            {
                grid.Fill(panel, panelSurface);
                isPanelDone = true;
            }
            if (wallEdges[i].Any(edge => edge.Top < bottom && edge.Bottom > top))
                grid.FillWall(wallEdges[i], walls[i].Surface, wallNearness[i]);
        }
        if (!isPanelDone)
            grid.Fill(panel, panelSurface);
        for (var i = 0; i < fronts.Length; i++)
            grid.Fill(fronts[i], 1 + i);
        for (var i = 0; i < insets.Length; i++)
            grid.Fill(insets[i], 1 + fronts.Length + i);
    }

    /// <summary>Light scattered in the camera's own lens, which makes lit things look lit.</summary>
    private WallRaster GlareOf(WallView view)
    {
        var area = new RectD(0, 0, photo.Width, photo.Height);
        var lit = solid.Insets.Count > 0 ? solid.Insets : solid.Fronts;
        var shapes = lit.Select(front => Clipper.RectClip(area, new PathsD(front.Select(path =>
            new PathD(path.Select(p =>
            {
                var at = view.Project(p.x, p.y, solid.Front);
                return new PointD(at.X, at.Y);
            }))))));
        var source = WallRaster.Cover(area, photo.Width / GlareColumns, shapes);
        var strength = light.Lighting == Lighting.Halo ? 0.35f : 1;
        return source.Blur(photo.Width * 0.004).Times(0.24f * strength)
            .Plus(source.Blur(photo.Width * 0.013).Times(0.17f * strength))
            .Plus(source.Blur(photo.Width * 0.045).Times(0.11f * strength));
    }

    private static bool IsSeen(SideWall wall, Triple eye)
    {
        var (nx, ny) = (wall.B.y - wall.A.y, wall.A.x - wall.B.x);
        return nx * (eye.X - wall.A.x) + ny * (eye.Y - wall.A.y) > 0;
    }

    /// <summary>One over the distance to a side's plane, which is even across the picture.</summary>
    private static Vector3 NearnessOf(SideWall wall, WallView view)
    {
        var (nx, ny) = (wall.B.y - wall.A.y, wall.A.x - wall.B.x);
        var away = nx * (wall.A.x - view.Eye.X) + ny * (wall.A.y - view.Eye.Y);
        return new Vector3(Share(view.Lens.A), Share(view.Lens.B), Share(view.Lens.C));

        float Share(Triple column) => (float)((nx * column.X + ny * column.Y) / away);
    }

    private static ScreenEdge[] EdgesOf(SideWall wall, WallView view)
    {
        var (lowA, lowB) = (view.Project(wall.A.x, wall.A.y, wall.Low), view.Project(wall.B.x, wall.B.y, wall.Low));
        var (highA, highB) = (view.Project(wall.A.x, wall.A.y, wall.High),
            view.Project(wall.B.x, wall.B.y, wall.High));
        return [ScreenEdge.From(lowA, lowB), ScreenEdge.From(lowB, highB), ScreenEdge.From(highB, highA),
            ScreenEdge.From(highA, lowA)];
    }

    private static ScreenEdge[] EdgesOf(PathsD shape, WallView view, double height) => shape.SelectMany(path =>
    {
        var corners = path.Select(p => view.Project(p.x, p.y, height)).ToList();
        return corners.Select((corner, i) => ScreenEdge.From(corner, corners[(i + 1) % corners.Count]));
    }).ToArray();

    /// <summary>The pixels that show a piece of the wall; all of them when it runs past the camera.</summary>
    private PixelBox BoxOf(RectD area, WallView view)
    {
        PixelPoint[] corners = [new(area.left, area.top), new(area.right, area.top), new(area.right, area.bottom),
            new(area.left, area.bottom)];
        if (corners.Any(corner => !view.IsAhead(corner.X, corner.Y)))
            return new PixelBox(0, 0, photo.Width, photo.Height);
        var seen = corners.Select(corner => view.Project(corner.X, corner.Y)).ToList();
        return PixelBox.Around(seen.Select((corner, i) => ScreenEdge.From(corner, seen[(i + 1) % 4])), photo);
    }

    /// <summary>Right and bottom are the first pixels outside.</summary>
    private readonly record struct PixelBox(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public bool IsEmpty => Right <= Left || Bottom <= Top;

        public bool Holds(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

        public static PixelBox Around(IEnumerable<ScreenEdge> edges, PixelImage photo)
        {
            var (left, top, right, bottom) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            foreach (var edge in edges)
            {
                var end = edge.At(edge.Bottom);
                (left, right) = (Math.Min(left, Math.Min(edge.X, end)), Math.Max(right, Math.Max(edge.X, end)));
                (top, bottom) = (Math.Min(top, edge.Top), Math.Max(bottom, edge.Bottom));
            }
            return left > right ? default : new PixelBox((int)Math.Clamp(Math.Floor(left), 0, photo.Width),
                (int)Math.Clamp(Math.Floor(top), 0, photo.Height), (int)Math.Clamp(Math.Ceiling(right), 0, photo.Width),
                (int)Math.Clamp(Math.Ceiling(bottom), 0, photo.Height));
        }
    }
}
