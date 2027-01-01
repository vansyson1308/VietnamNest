using PdfSharp.Drawing;

namespace VietnamNest.Shop.Documents;

/// <summary>The colors of every document: one accent and grays that stay apart on a black-and-white printer.</summary>
internal static class Ink
{
    public static readonly XColor Accent = XColor.FromArgb(0x0B, 0x4F, 0x6C);
    public static readonly XColor Text = XColor.FromArgb(0x1A, 0x20, 0x24);
    public static readonly XColor Muted = XColor.FromArgb(0x58, 0x64, 0x6B);
    public static readonly XColor Rule = XColor.FromArgb(0xC3, 0xCB, 0xD0);
    public static readonly XColor Tint = XColor.FromArgb(0xE7, 0xEF, 0xF3);
    public static readonly XColor Pale = XColor.FromArgb(0xF5, 0xF7, 0xF8);
    public static readonly XColor Alert = XColor.FromArgb(0x9C, 0x2F, 0x00);
    public static readonly XColor White = XColors.White;
    public static readonly XColor Black = XColors.Black;
}
