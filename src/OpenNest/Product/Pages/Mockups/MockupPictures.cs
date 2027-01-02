#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>The finished pictures: to send, to paste and to print. Slow enough for the background.</summary>
internal static class MockupPictures
{
    private const int PrintedSide = 2200;
    private const int PrintedQuality = 88;

    private static readonly Color Strip = Color.FromArgb(0x1A, 0x22, 0x30);

    /// <summary>The photo with the sign on it and a line under it. Null when the sign cannot be drawn there.</summary>
    /// <param name="longestSide">Of the photo in pixels; a smaller photo stays as it is.</param>
    public static Bitmap? Draw(ShopSession session, SignMockup mockup, SignBuild build, int longestSide)
    {
        var photo = PhotoFiles.Open(session.Photos.Read(mockup.Photo)).Image.Shrink(longestSide);
        var drawn = MockupRenderer.Render(photo, mockup, build, MockupDesk.LookOf(build, session.Prices));
        if (drawn is null)
            return null;
        var (width, height) = MockupRenderer.SizeOf(build);
        using var picture = PhotoFiles.ToBitmap(drawn);
        return WithLine(picture, MockupText.ShopLine(session.Profiles.Load().Value),
            MockupText.Caption(mockup, width * mockup.Scale, height * mockup.Scale));
    }

    /// <summary>A page for each sign of the order that has a photo and is wanted in the quote.</summary>
    public static IReadOnlyList<QuotePhoto> ForQuote(ShopSession session, Order order, IReadOnlyList<SignBuild> builds)
    {
        var photos = new List<QuotePhoto>();
        foreach (var (sign, mockup) in order.Mockups.Where(item => item.Mockup.IsInQuote && item.Sign < builds.Count))
        {
            using var picture = TryDraw(session, mockup, builds[sign]);
            if (picture is null)
                continue;
            var name = QuoteBuilder.NameOf(builds[sign].Spec);
            var light = mockup.IsNight ? "buổi tối" : "ban ngày";
            photos.Add(new QuotePhoto(PhotoFiles.ToJpeg(picture, PrintedQuality),
                name.Length > 0 ? $"Biển “{name}”, {light}" : $"Biển chữ, {light}"));
        }
        return photos;
    }

    /// <summary>A quote whose photo got lost still goes out; the sign page tells of the photo.</summary>
    private static Bitmap? TryDraw(ShopSession session, SignMockup mockup, SignBuild build)
    {
        try
        {
            return Draw(session, mockup, build, PrintedSide);
        }
        catch (ShopDataException error)
        {
            Trace.TraceWarning(error.ToString());
            return null;
        }
    }

    /// <summary>A dark strip under the photo, so the words cover nothing of it.</summary>
    internal static Bitmap WithLine(Bitmap picture, string left, string right)
    {
        var height = System.Math.Max(28, picture.Width / 32);
        var result = new Bitmap(picture.Width, picture.Height + height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(result);
        graphics.Clear(Strip);
        graphics.DrawImage(picture, 0, 0, picture.Width, picture.Height);
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        var room = new RectangleF(height * 0.45f, picture.Height, picture.Width - height * 0.9f, height);
        using var font = FontThatFits(graphics, left + "    " + right, room.Width, height * 0.48f);
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        graphics.DrawString(left, font, Brushes.White, room, format);
        format.Alignment = StringAlignment.Far;
        using var quiet = new SolidBrush(Color.FromArgb(0xD5, 0xDB, 0xE3));
        graphics.DrawString(right, font, quiet, room, format);
        return result;
    }

    private static Font FontThatFits(Graphics graphics, string text, float width, float pixels)
    {
        for (var size = pixels; ; size *= 0.92f)
        {
            var font = new Font(Theme.Body.FontFamily, size, FontStyle.Regular, GraphicsUnit.Pixel);
            if (size < 9 || graphics.MeasureString(text, font).Width < width)
                return font;
            font.Dispose();
        }
    }
}
