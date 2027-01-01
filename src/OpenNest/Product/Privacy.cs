#nullable enable
using System;

namespace OpenNest.Product;

/// <summary>Hides what things cost the shop while a customer is looking. F8 turns it on and off everywhere.</summary>
internal static class Privacy
{
    private static bool hidesCosts;

    public static event EventHandler? Changed;

    public static bool HidesCosts
    {
        get => hidesCosts;
        set
        {
            if (hidesCosts == value)
                return;
            hidesCosts = value;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
