#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Says about one letter what a shop asks about it, when it is clicked.</summary>
public static class LetterText
{
    /// <summary>"Chữ Ế: 210 x 400 mm, 2 mảnh (thân chữ, dấu sắc), nét hẹp nhất 31 mm, 12 LED, thành 3.1 m."</summary>
    public static string Of(SignBuild build, int glyph)
    {
        if (glyph < 0 || glyph >= build.Artwork.Glyphs.Count)
            return "";
        var facts = new List<string>();
        var letter = build.Letters.FirstOrDefault(item => item.Glyph == glyph);
        var shape = build.Artwork.Glyphs[glyph].Shape;
        facts.Add($"{PriceText.Number(shape.Width, 0)} x {PriceText.Number(shape.Height, 0)} mm");
        if (letter is { PieceCount: > 1 })
            facts.Add($"{letter.PieceCount} mảnh ({string.Join(", ", letter.Pieces.Select(piece => piece.Name))})");
        if (letter is { NarrowestStrokeMm: > 0 })
            facts.Add($"nét hẹp nhất {PriceText.Number(letter.NarrowestStrokeMm, 0)} mm");
        if (build.Leds?.Positions.Count(led => led.Glyph == glyph) is > 0 and var leds)
            facts.Add($"{leds} LED");
        if (build.Returns.Where(strip => strip.Glyph == glyph).Sum(strip => strip.LengthMm) is > 0 and var sides)
            facts.Add($"thành {PriceText.Number(sides / 1000)} m");
        var least = letter?.SmallestHeightMm is > 0 and var height
            ? $" Kiểu này làm được khi chữ cao từ {PriceText.Number(height.Value, 0)} mm."
            : "";
        return $"{NameOf(build.Artwork.Glyphs[glyph].Text)}: {string.Join(", ", facts)}.{least}";
    }

    /// <summary>The notices about one letter, all of them: the list beside the sign may leave out small ones.</summary>
    public static IReadOnlyList<Notice> NoticesOf(SignBuild build, int glyph) =>
        build.Notices.Where(notice => notice.Glyphs.Contains(glyph)).ToList();

    private static string NameOf(string text) => text.Length > 2 ? text : $"Chữ {text}";
}
