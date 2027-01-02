#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>A photo the right way up and no larger than it needs to be.</summary>
/// <param name="Focal35Mm">The lens the phone noted in the file, or null.</param>
internal sealed record OpenedPhoto(PixelImage Image, double? Focal35Mm);

/// <summary>Between photo files, Windows pictures and the pixels a mockup is drawn with.</summary>
internal static class PhotoFiles
{
    /// <summary>Twelve megapixels at the usual shape: more only makes files slow to send.</summary>
    public const int LongestSide = 4096;

    public static readonly string[] Extensions =
        [".jpg", ".jpeg", ".png", ".webp", ".bmp", ".heic", ".heif", ".jfif"];

    private const int OrientationId = 0x0112;
    private const int FocalLengthId = 0xA405;
    private const int QualityOfPhotos = 92;

    public static bool IsPhoto(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <exception cref="ShopDataException">Windows cannot read it; the message is Vietnamese.</exception>
    public static OpenedPhoto Open(string path)
    {
        try
        {
            return Open(File.ReadAllBytes(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw Unreadable("Không mở được file ảnh. Chép ảnh về máy này rồi chọn lại.", error);
        }
        catch (ShopDataException error) when (Path.GetExtension(path).ToLowerInvariant() is ".heic" or ".heif")
        {
            throw Unreadable("Máy này chưa mở được ảnh HEIC của iPhone. Gửi ảnh qua Zalo để có file JPG, "
                + "hoặc mở ảnh trên điện thoại rồi chụp màn hình.", error);
        }
    }

    public static OpenedPhoto Open(byte[] file)
    {
        try
        {
            using var stream = new MemoryStream(file);
            using var picture = Image.FromStream(stream);
            return Open(picture);
        }
        catch (Exception error) when (error is ArgumentException or ExternalException or OutOfMemoryException)
        {
            // Windows says "out of memory" for a picture it does not understand.
            throw Unreadable("File này không phải ảnh, hoặc ảnh đã hỏng. Chọn ảnh khác.", error);
        }
    }

    public static OpenedPhoto Open(Image picture)
    {
        picture.RotateFlip(TurnFor(NumberIn(picture, OrientationId) ?? 1));
        var focal = NumberIn(picture, FocalLengthId);
        return new OpenedPhoto(ToPixels(picture), focal is > 0 ? focal : null);
    }

    public static Bitmap ToBitmap(PixelImage image)
    {
        var bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppRgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.WriteOnly,
            PixelFormat.Format32bppRgb);
        for (var y = 0; y < image.Height; y++)
            Marshal.Copy(image.Pixels, y * image.Stride, data.Scan0 + y * data.Stride, image.Stride);
        bitmap.UnlockBits(data);
        return bitmap;
    }

    public static byte[] ToJpeg(Image picture, int quality = QualityOfPhotos)
    {
        var encoder = ImageCodecInfo.GetImageEncoders().First(codec => codec.FormatID == ImageFormat.Jpeg.Guid);
        using var settings = new EncoderParameters(1);
        settings.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
        using var stream = new MemoryStream();
        picture.Save(stream, encoder, settings);
        return stream.ToArray();
    }

    private static ShopDataException Unreadable(string message, Exception cause) =>
        new(DataFault.Damaged, message, null, cause);

    private static PixelImage ToPixels(Image picture)
    {
        var factor = System.Math.Min(1, LongestSide / (double)System.Math.Max(picture.Width, picture.Height));
        var (width, height) = ((int)System.Math.Round(picture.Width * factor),
            (int)System.Math.Round(picture.Height * factor));
        using var bitmap = new Bitmap(System.Math.Max(1, width), System.Math.Max(1, height),
            PixelFormat.Format32bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var edges = new ImageAttributes())
        {
            graphics.Clear(Color.White);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            edges.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(picture, new Rectangle(0, 0, bitmap.Width, bitmap.Height), 0, 0, picture.Width,
                picture.Height, GraphicsUnit.Pixel, edges);
        }
        var image = new PixelImage(bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly,
            PixelFormat.Format32bppRgb);
        for (var y = 0; y < image.Height; y++)
            Marshal.Copy(data.Scan0 + y * data.Stride, image.Pixels, y * image.Stride, image.Stride);
        bitmap.UnlockBits(data);
        return image;
    }

    private static int? NumberIn(Image picture, int id)
    {
        if (!picture.PropertyIdList.Contains(id) || picture.GetPropertyItem(id)?.Value is not { Length: >= 2 } value)
            return null;
        return BitConverter.ToUInt16(value);
    }

    /// <summary>The eight ways a phone can have been held, as numbered by the EXIF standard.</summary>
    private static RotateFlipType TurnFor(int orientation) => orientation switch
    {
        2 => RotateFlipType.RotateNoneFlipX,
        3 => RotateFlipType.Rotate180FlipNone,
        4 => RotateFlipType.Rotate180FlipX,
        5 => RotateFlipType.Rotate90FlipX,
        6 => RotateFlipType.Rotate90FlipNone,
        7 => RotateFlipType.Rotate270FlipX,
        8 => RotateFlipType.Rotate270FlipNone,
        _ => RotateFlipType.RotateNoneFlipNone,
    };
}
