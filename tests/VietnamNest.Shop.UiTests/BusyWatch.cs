using System.Collections.Concurrent;

namespace VietnamNest.Shop.UiTests;

/// <summary>Counts what controls do between two pauses, to name the one that never comes to rest.</summary>
internal static class BusyWatch
{
    private static readonly ConcurrentDictionary<string, int> Counts = new();
    private static volatile string last = "";

    public static void Follow(Control root)
    {
        root.Layout += (_, e) => Count("layout", root, $"{e.AffectedControl?.GetType().Name}.{e.AffectedProperty}");
        root.SizeChanged += (_, _) => Count("size", root, root.Size.ToString());
        root.VisibleChanged += (_, _) => Count("visible", root, root.Visible.ToString());
        root.GotFocus += (_, _) => Count("focus", root, "");
        root.ControlAdded += (_, e) => Follow(e.Control!);
        foreach (Control child in root.Controls)
            Follow(child);
    }

    public static void Clear() => Counts.Clear();

    /// <summary>The busiest controls and the last thing that happened.</summary>
    public static string Report() => string.Join("; ", Counts.OrderByDescending(count => count.Value).Take(8)
        .Select(count => $"{count.Key} x{count.Value}")) + $"; last {last}";

    private static void Count(string what, Control control, string detail)
    {
        var key = $"{what} {control.GetType().Name} \"{control.Text}\"";
        Counts.AddOrUpdate(key, 1, (_, count) => count + 1);
        last = $"{key} {detail}";
    }
}
