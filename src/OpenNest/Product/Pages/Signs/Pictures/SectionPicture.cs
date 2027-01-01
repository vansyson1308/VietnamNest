#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>
/// A letter cut through, seen from above: the wall at the top, the front people see at the bottom.
/// Drawn from the construction itself, so a kind the shop makes up gets its own picture.
/// </summary>
internal static class SectionPicture
{
    private static readonly Color Metal = Color.FromArgb(112, 122, 134);
    private static readonly Color Foam = Color.FromArgb(176, 184, 193);
    private static readonly Color Acrylic = Color.FromArgb(96, 172, 222);
    private static readonly Color Light = Color.FromArgb(250, 190, 60);

    private const float Wall = 5;
    private const float Sheet = 4;
    private const float Side = 3.5f;

    public static void Draw(Graphics graphics, SignConstruction construction, RectangleF box)
    {
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        DrawWall(graphics, box);
        var body = new RectangleF(box.X + box.Width * 0.14f, box.Y + Wall + 2, box.Width * 0.72f,
            box.Height - Wall - 4);
        if (construction.StandoffMm > 0)
            body = DrawStandoff(graphics, body, construction.Lighting == Lighting.Halo);
        if (construction.IsPanel)
            DrawPanel(graphics, construction, new RectangleF(box.X + 2, body.Y, box.Width - 4, body.Height));
        else if (construction.ReturnMaterialId is null)
            DrawFlat(graphics, construction, body);
        else
            DrawRaised(graphics, construction, body);
        graphics.Restore(state);
    }

    private static void DrawWall(Graphics graphics, RectangleF box)
    {
        using var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.FieldBorder, Theme.Sunken);
        graphics.FillRectangle(hatch, box.X, box.Y, box.Width, Wall);
    }

    /// <summary>Pins that hold the letter off the wall, and light that escapes between.</summary>
    private static RectangleF DrawStandoff(Graphics graphics, RectangleF body, bool isLit)
    {
        const float gap = 9;
        using var pin = new Pen(Metal, 2);
        foreach (var x in new[] { body.X + body.Width * 0.25f, body.X + body.Width * 0.75f })
            graphics.DrawLine(pin, x, body.Y - 2, x, body.Y + gap);
        if (isLit)
        {
            using var ray = new Pen(Light, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLine(ray, body.X - 2, body.Y + gap - 2, body.X - 12, body.Y + 2);
            graphics.DrawLine(ray, body.Right + 2, body.Y + gap - 2, body.Right + 12, body.Y + 2);
        }
        return new RectangleF(body.X, body.Y + gap, body.Width, body.Height - gap);
    }

    private static void DrawRaised(Graphics graphics, SignConstruction construction, RectangleF body)
    {
        var sides = construction.ReturnMaterialId!.Contains("formex") ? Foam : Metal;
        var front = construction.Lighting == Lighting.Front ? 9f : 2f;
        body.Height -= front;
        Fill(graphics, sides, body.X, body.Y, Side, body.Height);
        Fill(graphics, sides, body.Right - Side, body.Y, Side, body.Height);
        foreach (var layer in construction.Layers)
        {
            var inset = layer.OffsetMm < 0 ? Side : 0;
            var (x, width) = (body.X + inset, body.Width - 2 * inset);
            if (layer.Role == LayerRole.Back)
                Fill(graphics, ColorOf(layer), body.X + Side, body.Y, body.Width - 2 * Side, Sheet);
            else if (layer.Role == LayerRole.Face)
                Fill(graphics, ColorOf(layer), x, body.Bottom - Sheet, width, Sheet);
            else if (layer.Role == LayerRole.Rim)
                DrawRim(graphics, body);
        }
        if (construction.Lighting == Lighting.None)
            return;
        var isHalo = construction.Lighting == Lighting.Halo;
        DrawLeds(graphics, new RectangleF(body.X + Side, body.Y + Sheet, body.Width - 2 * Side, 4));
        if (!isHalo)
            DrawRays(graphics, body.X + 8, body.Right - 8, body.Bottom + 3);
    }

    // The ring turns in over the edge of the acrylic.
    private static void DrawRim(Graphics graphics, RectangleF body)
    {
        Fill(graphics, Metal, body.X, body.Bottom, body.Width * 0.16f, 2.5f);
        Fill(graphics, Metal, body.Right - body.Width * 0.16f, body.Bottom, body.Width * 0.16f, 2.5f);
    }

    private static void DrawFlat(Graphics graphics, SignConstruction construction, RectangleF body)
    {
        var layers = construction.Layers.OrderBy(layer => layer.Role == LayerRole.Face).ToList();
        var y = body.Y;
        foreach (var layer in layers)
        {
            var height = layer.Role == LayerRole.Core ? body.Height * 0.45f : 6;
            Fill(graphics, ColorOf(layer), body.X, y, body.Width, height);
            y += height + 0.5f;
        }
    }

    private static void DrawPanel(Graphics graphics, SignConstruction construction, RectangleF body)
    {
        body.Height -= 9;
        var hole = new RectangleF(body.X + body.Width * 0.32f, body.Bottom - Sheet, body.Width * 0.36f, Sheet);
        Fill(graphics, Metal, body.X, body.Y, 2.5f, body.Height);
        Fill(graphics, Metal, body.Right - 2.5f, body.Y, 2.5f, body.Height);
        Fill(graphics, Metal, body.X, hole.Y, hole.X - body.X, Sheet);
        Fill(graphics, Metal, hole.Right, hole.Y, body.Right - hole.Right, Sheet);
        Fill(graphics, Acrylic, hole.X - 7, hole.Y - Sheet, hole.Width + 14, Sheet);
        if (construction.Lighting == Lighting.None)
            return;
        DrawLeds(graphics, new RectangleF(hole.X, body.Y, hole.Width, 4));
        DrawRays(graphics, hole.X + 3, hole.Right - 3, body.Bottom + 3);
    }

    private static void DrawLeds(Graphics graphics, RectangleF row)
    {
        const int count = 3;
        for (var i = 0; i < count; i++)
            Fill(graphics, Light, row.X + row.Width * (i + 0.5f) / count - 4, row.Y, 8, row.Height);
    }

    private static void DrawRays(Graphics graphics, float left, float right, float top)
    {
        const int count = 4;
        using var ray = new Pen(Light, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (var i = 0; i < count; i++)
        {
            var x = left + (right - left) * i / (count - 1);
            graphics.DrawLine(ray, x, top, x, top + 5);
        }
    }

    private static Color ColorOf(SignLayer layer) => layer.MaterialId switch
    {
        var id when id.StartsWith("mica") => Acrylic,
        var id when id.StartsWith("formex") => Foam,
        _ => Metal,
    };

    private static void Fill(Graphics graphics, Color color, float x, float y, float width, float height)
    {
        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, x, y, width, height);
    }
}
