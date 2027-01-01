#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>The fonts of this computer, for picking one.</summary>
public static class FontCatalog
{
    private const int Bold = 600;

    // Heavy and even strokes hold LEDs. All of these come with Windows except the last.
    private static readonly string[] GoodForSigns = ["Arial", "Tahoma", "Segoe UI", "Verdana", "DejaVu Sans"];

    /// <summary>Fonts whose name holds the typed words, the ones that write Vietnamese unless all are asked for.</summary>
    public static IReadOnlyList<InstalledFont> Find(IReadOnlyList<InstalledFont> fonts, string typed,
        bool onlyVietnamese)
    {
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fonts.Where(font => !onlyVietnamese || font.Vietnamese != VietnameseSupport.None)
            .Where(font => words.All(word => NameOf(font).Contains(word, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>A bold upright font that writes every Vietnamese letter, or null when there is none at all.</summary>
    public static FontChoice? Default(IReadOnlyList<InstalledFont> fonts)
    {
        var usable = fonts.Where(font => font.Vietnamese == VietnameseSupport.FullUnicode && !font.IsItalic).ToList();
        var good = GoodForSigns
            .Select(family => usable.Find(font => font.Family == family && font.Weight >= Bold))
            .FirstOrDefault(font => font is not null);
        return (good ?? usable.Find(font => font.Weight >= Bold) ?? usable.FirstOrDefault()
            ?? fonts.FirstOrDefault())?.ToChoice();
    }

    /// <summary>The font picked before, as long as it is still installed.</summary>
    public static FontChoice? StillThere(IReadOnlyList<InstalledFont> fonts, FontChoice? choice) =>
        choice is null ? null : fonts.FirstOrDefault(font => font.FilePath == choice.FilePath
            && font.FaceIndex == choice.FaceIndex)?.ToChoice();

    public static string NameOf(InstalledFont font) => NameOf(font.Family, font.Style);

    public static string NameOf(FontChoice font) => NameOf(font.Family, font.Style);

    /// <summary>"Arial Bold"; a plain face goes by its family alone.</summary>
    private static string NameOf(string family, string style) =>
        style is "" or "Regular" or "Normal" or "Book" ? family : $"{family} {style}";
}
