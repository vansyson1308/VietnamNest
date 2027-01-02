#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VietnamNest.Shop.Cutting.Export;

namespace OpenNest.Product;

/// <summary>Written files one on a line with what each is, the rest of a long list as a count.</summary>
internal static class FileListText
{
    private const int MostShown = 8;

    public static string Of(IReadOnlyList<ExportedFile> files)
    {
        var lines = files.Take(MostShown).Select(file => $"{Path.GetFileName(file.Path)}   {file.Title}").ToList();
        if (files.Count > MostShown)
            lines.Add($"và {files.Count - MostShown} file nữa");
        return string.Join("\n", lines);
    }
}
