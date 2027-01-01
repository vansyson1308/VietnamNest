using System.Text;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>
/// Writes files so that a machine never reads half of one: each is written beside its place under
/// another name and only renamed once it is whole.
/// </summary>
internal static class AtomicFiles
{
    public static void Write(IReadOnlyList<(string Path, string Text)> files, bool overwrite)
    {
        var waiting = files
            .Select(file => (Draft: $"{file.Path}.{Guid.NewGuid():N}.tmp", file.Path, file.Text)).ToList();
        try
        {
            foreach (var file in waiting)
                WriteDraft(file.Draft, file.Text);
            foreach (var file in waiting)
                File.Move(file.Draft, file.Path, overwrite);
        }
        finally
        {
            foreach (var file in waiting)
                File.Delete(file.Draft);
        }
    }

    private static void WriteDraft(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        stream.Write(new UTF8Encoding(false).GetBytes(text));
        stream.Flush(flushToDisk: true);
    }
}
