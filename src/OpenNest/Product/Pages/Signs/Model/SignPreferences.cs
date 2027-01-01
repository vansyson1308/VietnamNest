#nullable enable
using System;
using System.IO;
using System.Text.Json;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>What the shop picked last time, to start the next sign from.</summary>
public sealed record SignPreferences
{
    private const string FileName = "lam-bien.json";

    public FontChoice? Font { get; init; }
    public string ConstructionId { get; init; } = "";
    public double CapHeightMm { get; init; } = 300;
    public PriceMethod? Method { get; init; }
    public bool OnlyVietnameseFonts { get; init; } = true;
    public bool HidesCost { get; init; }
    public string ExportFolder { get; init; } = "";

    public static SignPreferences Load(ShopFolder folder) =>
        SmallFile.Read<SignPreferences>(Path.Combine(folder.Root, FileName)) ?? new SignPreferences();

    public void Save(ShopFolder folder) => SmallFile.Write(Path.Combine(folder.Root, FileName), this);
}

/// <summary>Files the page can do without: a broken one counts as missing, a failed write is not an error.</summary>
internal static class SmallFile
{
    public static T? Read<T>(string path) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), ShopJson.Options);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
            or NotSupportedException or ArgumentException or ShopDataException)
        {
            return null;
        }
    }

    /// <summary>Writes beside the file first, so a power cut leaves the old one whole.</summary>
    public static bool Write<T>(string path, T value)
    {
        var next = path + ".moi";
        try
        {
            File.WriteAllBytes(next, JsonSerializer.SerializeToUtf8Bytes(value, ShopJson.Options));
            File.Move(next, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // It is offered again next time; nothing is lost.
        }
    }
}
