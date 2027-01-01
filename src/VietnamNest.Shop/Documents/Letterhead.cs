using PdfSharp.Drawing;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.Documents;

/// <summary>The top of the first page: who the shop is, which paper this is and its number.</summary>
internal static class Letterhead
{
    private const double TitleWidth = 66;
    private const double LogoWidth = 34;
    private const double LogoHeight = 20;

    /// <param name="lines">Under the title, such as the number and the date.</param>
    public static void Draw(PaperFlow flow, ShopProfile shop, string title, params string[] lines)
    {
        var top = flow.Y;
        var left = flow.Left;
        if (DrawLogo(flow.Page, shop.LogoPath, new Box(left, top, LogoWidth, LogoHeight)) is { } logo)
            left += logo.Width + 5;
        var width = flow.Right - TitleWidth - 4 - left;
        var bottom = DrawShop(flow.Page, shop, left, top, width);
        var end = DrawTitle(flow.Page, title, lines, flow.Right - TitleWidth, top);
        flow.Y = Math.Max(Math.Max(bottom, end), left > flow.Left ? top + LogoHeight : top) + 2.5;
        flow.Page.Line(flow.Left, flow.Y, flow.Right, flow.Y, Ink.Accent, 0.6);
        flow.Gap(4.5);
    }

    private static double DrawShop(PrintPage page, ShopProfile shop, double left, double top, double width)
    {
        var y = top;
        if (!string.IsNullOrWhiteSpace(shop.Name))
            y = page.Paragraph(shop.Name, left, y, width, new TextStyle(11.5, true, Ink.Accent)) + 0.5;
        var contact = OrderText.Joined(OrderText.Labeled("ĐT", shop.Phone), shop.Email);
        foreach (var line in new[] { shop.Address, contact, OrderText.Labeled("MST", shop.TaxCode) })
        {
            if (!string.IsNullOrWhiteSpace(line))
                y = page.Paragraph(line, left, y, width, TextStyle.Small);
        }
        return y;
    }

    private static double DrawTitle(PrintPage page, string title, string[] lines, double left, double top)
    {
        var style = new TextStyle(17, true, Ink.Accent);
        while (PrintText.Width(title, style) > TitleWidth)
            style = style with { Points = style.Points - 0.5 };
        var y = page.Paragraph(title, left, top - 1, TitleWidth, style, TextAnchor.Right);
        foreach (var line in lines.Where(line => line.Length > 0))
            y = page.Paragraph(line, left, y, TitleWidth, TextStyle.Body, TextAnchor.Right);
        return y;
    }

    /// <summary>The box the logo took; null when there is none or the file is not a picture.</summary>
    private static Box? DrawLogo(PrintPage page, string? path, Box room)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var image = XImage.FromStream(new MemoryStream(bytes, 0, bytes.Length, false, true));
            var scale = Math.Min(room.Width / image.PixelWidth, room.Height / image.PixelHeight);
            var box = new Box(room.X, room.Y, image.PixelWidth * scale, image.PixelHeight * scale);
            page.Image(image, box);
            return box;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A quote without its logo still goes out; one that fails to print does not.
            return null;
        }
    }
}
