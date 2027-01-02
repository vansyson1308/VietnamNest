#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>A color the way a customer asks for it.</summary>
public sealed record NamedColor(string Name, Color Color);

/// <summary>What a sign looks like on screen. Only a picture: the real sheet may differ.</summary>
public static class SignColors
{
    public static readonly Color MilkyWhite = Color.FromArgb(250, 250, 246);
    public static readonly Color WarmLight = Color.FromArgb(255, 236, 190);
    public static readonly Color Glow = Color.FromArgb(255, 205, 120);

    public static IReadOnlyList<NamedColor> Choices { get; } =
    [
        new("đỏ", Color.FromArgb(206, 32, 41)), new("vàng", Color.FromArgb(245, 184, 0)),
        new("cam", Color.FromArgb(238, 112, 20)), new("xanh lá", Color.FromArgb(0, 135, 74)),
        new("xanh dương", Color.FromArgb(0, 84, 166)), new("hồng", Color.FromArgb(226, 72, 130)),
        new("tím", Color.FromArgb(110, 62, 145)), new("nâu", Color.FromArgb(110, 70, 42)),
        new("đen", Color.FromArgb(38, 38, 40)), new("trắng", Color.FromArgb(248, 248, 248)),
    ];

    public static Color Of(SheetMaterial? material, string chosen = "")
    {
        if (chosen.Length > 0 && Choices.FirstOrDefault(choice => choice.Name == chosen) is { } picked)
            return picked.Color;
        return material switch
        {
            null => MilkyWhite,
            { Color: var color } when color.Contains("gương vàng") => Color.FromArgb(212, 172, 78),
            { Color: var color } when color.Contains("gương") => Color.FromArgb(206, 212, 218),
            { Color: "trong" } => Color.FromArgb(214, 232, 240),
            { Color: "màu" } => Choices[0].Color,
            _ => OfFamily(material.Family),
        };
    }

    private static Color OfFamily(MaterialFamily family) => family switch
    {
        MaterialFamily.Acrylic => MilkyWhite,
        MaterialFamily.Formex => Color.FromArgb(244, 244, 240),
        MaterialFamily.AluComposite => Color.FromArgb(222, 226, 230),
        MaterialFamily.Stainless or MaterialFamily.StainlessMirror => Color.FromArgb(188, 193, 198),
        MaterialFamily.Steel => Color.FromArgb(150, 156, 163),
        MaterialFamily.Galvanized => Color.FromArgb(172, 179, 186),
        MaterialFamily.Aluminium => Color.FromArgb(204, 208, 212),
        MaterialFamily.Wood => Color.FromArgb(205, 170, 125),
        _ => Color.FromArgb(210, 214, 218),
    };
}
