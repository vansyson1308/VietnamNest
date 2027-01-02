#nullable enable
using System;
using System.Windows.Forms;
using OpenNest.Help;

namespace OpenNest.Product;

/// <summary>
/// The guide's topics for the shop window. help/vi/topics.json maps each to a page; never rename one.
/// </summary>
internal static class ShopHelp
{
    public const string Sign = "lam-bien";
    public const string Laser = "bao-gia-laser";
    public const string FileCheck = "soi-file";
    public const string Machines = "may-cat";
    public const string Router = "dao-va-z0";
    public const string Orders = "don-hang";
    public const string Offcuts = "kho-tam-thua";
    public const string Prices = "bang-gia";
    public const string Cost = "gia-von";
    public const string Shop = "thong-tin-xuong";
    public const string Template = "duong-lap";
    public const string License = "ban-quyen";
    public const string Errors = "loi";

    /// <summary>Opens the guide. Tests, which have nobody to read it, replace it.</summary>
    internal static Action<IWin32Window, string> Open { get; set; } = HelpTopics.Show;

    public static string TopicOf(PageId? page) => page switch
    {
        PageId.Sign => Sign,
        PageId.Laser => Laser,
        PageId.Orders => Orders,
        PageId.Offcuts => Offcuts,
        PageId.Prices => Prices,
        PageId.Shop => Shop,
        _ => HelpTopics.Home,
    };
}
