namespace VietnamNest.Shop.UiTests;

/// <summary>Finds controls the way a screen reader names them.</summary>
internal static class ControlSearch
{
    public static IEnumerable<Control> All(this Control root) =>
        root.Controls.Cast<Control>().SelectMany(child => child.All().Prepend(child));

    /// <summary>The one control of a kind, also by its name when there are several.</summary>
    public static T Find<T>(this Control root, string? name = null) where T : Control =>
        root.All().OfType<T>().Single(control => name is null || control.AccessibleName == name);
}
