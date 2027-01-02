#nullable enable
using System.Drawing;

namespace OpenNest.Product;

/// <summary>Every color, font and distance of the shop screens. Pages take these and make up none.</summary>
internal static class Theme
{
    public static readonly Color Page = Hex(0xF4F6F8);
    public static readonly Color Surface = Color.White;
    public static readonly Color Sunken = Hex(0xEDF0F4);
    public static readonly Color Border = Hex(0xDCE1E7);
    public static readonly Color FieldBorder = Hex(0xB4BDC9);
    public static readonly Color Text = Hex(0x1A2230);
    public static readonly Color Muted = Hex(0x566171);
    public static readonly Color Disabled = Hex(0x98A2B0);

    public static readonly Color Accent = Hex(0x0F4C81);
    public static readonly Color AccentHover = Hex(0x0B3D68);
    public static readonly Color AccentDown = Hex(0x092F51);
    public static readonly Color AccentSoft = Hex(0xE5EEF7);

    public static readonly Color Warning = Hex(0xB9540A);
    public static readonly Color WarningSoft = Hex(0xFDF2E7);
    public static readonly Color Problem = Hex(0xB42318);
    public static readonly Color ProblemSoft = Hex(0xFCEDEB);
    public static readonly Color Good = Hex(0x1B7A43);
    public static readonly Color GoodSoft = Hex(0xE8F5ED);

    public const int Gap = 8;
    public const int Space = 16;
    public const int Wide = 24;
    public const int Radius = 6;

    /// <summary>Height of buttons and input fields, so they line up in a row.</summary>
    public const int FieldHeight = 36;

    public static readonly Font Small = new("Segoe UI", 10f);
    public static readonly Font SmallBold = new("Segoe UI Semibold", 10f);
    public static readonly Font Body = new("Segoe UI", 10.5f);
    public static readonly Font BodyBold = new("Segoe UI Semibold", 10.5f);
    public static readonly Font Section = new("Segoe UI Semibold", 12.5f);
    public static readonly Font Title = new("Segoe UI Semibold", 18f);
    public static readonly Font Figure = new("Segoe UI Semibold", 22f);

    private static Color Hex(int rgb) => Color.FromArgb(0xFF, rgb >> 16 & 0xFF, rgb >> 8 & 0xFF, rgb & 0xFF);
}
