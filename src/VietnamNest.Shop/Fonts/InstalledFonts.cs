using System.Collections.Concurrent;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Fonts;

/// <summary>One font face the shop can pick.</summary>
public sealed record InstalledFont(
    string Family, string Style, string FilePath, int FaceIndex, VietnameseSupport Vietnamese, int Weight,
    bool IsItalic)
{
    public FontChoice ToChoice() => new(Family, Style, FilePath, FaceIndex);
}

/// <summary>
/// Lists the fonts on this computer and in the shop's own font folder. Files already seen are not read
/// again until they change, and files that cannot be read are left out.
/// </summary>
public sealed class InstalledFonts
{
    private static readonly string[] Extensions = [".ttf", ".otf", ".ttc", ".otc"];

    private readonly record struct FileStamp(DateTime Changed, long Length);

    private readonly ConcurrentDictionary<string, (FileStamp Stamp, IReadOnlyList<InstalledFont> Faces)> known = new();
    private readonly IReadOnlyList<string> systemFolders;

    /// <param name="shopFolder">The shop's own fonts, or null.</param>
    /// <param name="systemFolders">Where the system keeps fonts; null for the usual places.</param>
    public InstalledFonts(string? shopFolder = null, IReadOnlyList<string>? systemFolders = null)
    {
        ShopFolder = shopFolder;
        this.systemFolders = systemFolders ?? DefaultFolders();
    }

    public string? ShopFolder { get; set; }

    /// <summary>Every readable face, by family then weight. Looks at the folders again on each call.</summary>
    public IReadOnlyList<InstalledFont> List() =>
        FindFiles()
            .AsParallel()
            .SelectMany(ReadFaces)
            .ToList()
            .OrderBy(font => font.Family, StringComparer.OrdinalIgnoreCase)
            .ThenBy(font => font.Weight)
            .ThenBy(font => font.IsItalic)
            .ThenBy(font => font.Style, StringComparer.OrdinalIgnoreCase)
            .ThenBy(font => font.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(font => font.FaceIndex)
            .ToList();

    /// <summary>The ".VnTimeH" that holds the accented capitals of ".VnTime".</summary>
    internal InstalledFont? CapitalsOf(FontFile font)
    {
        var companions = List().Where(other => other.Vietnamese == VietnameseSupport.Tcvn3
            && string.Equals(other.Family, font.Family + "H", StringComparison.OrdinalIgnoreCase)).ToList();
        return companions.Find(other => other.Style.Equals(font.Style, StringComparison.OrdinalIgnoreCase))
            ?? companions.FirstOrDefault();
    }

    private static List<string> DefaultFolders()
    {
        if (OperatingSystem.IsWindows())
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return
            [
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
                Path.Combine(local, "Microsoft", "Windows", "Fonts"),
            ];
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return ["/usr/share/fonts", Path.Combine(home, ".fonts")];
    }

    private List<string> FindFiles()
    {
        // Windows keeps its fonts flat; a folder inside holds ones the user took out.
        var files = systemFolders.SelectMany(folder => FindFiles(folder, !OperatingSystem.IsWindows()));
        if (ShopFolder is { Length: > 0 } shop)
            files = files.Concat(FindFiles(shop, true));
        return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> FindFiles(string folder, bool isRecursive)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = isRecursive,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };
        try
        {
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*", options)
                    .Where(path => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                    .ToList()
                : [];
        }
        catch (Exception error) when (FontFile.IsFileError(error))
        {
            return [];
        }
    }

    private IReadOnlyList<InstalledFont> ReadFaces(string path)
    {
        try
        {
            var file = new FileInfo(path);
            var stamp = new FileStamp(file.LastWriteTimeUtc, file.Length);
            if (known.TryGetValue(path, out var seen) && seen.Stamp == stamp)
                return seen.Faces;
            var faces = ReadFile(path);
            known[path] = (stamp, faces);
            return faces;
        }
        catch (Exception error) when (FontFile.IsFileError(error))
        {
            // In use or just removed: try again next time.
            return [];
        }
    }

    private static List<InstalledFont> ReadFile(string path)
    {
        using var stream = FontFile.OpenShared(path);
        var faces = new List<InstalledFont>();
        try
        {
            var count = FontTables.CountFaces(stream);
            for (var i = 0; i < count; i++)
                faces.Add(ReadFace(stream, path, i));
        }
        catch (FontException)
        {
            // Keep the faces read before the damage.
        }
        return faces;
    }

    private static InstalledFont ReadFace(Stream stream, string path, int index)
    {
        var tables = FontTables.Read(stream, index, FontFile.ListingTables);
        var details = FontDetails.Read(tables, Path.GetFileNameWithoutExtension(path));
        var support = LetterComposer.SupportOf(new CharacterMap(tables.Require("cmap")), details.Names.Family);
        return new InstalledFont(details.Names.Family, details.Names.Style, path, index, support, details.Weight,
            details.IsItalic);
    }
}
