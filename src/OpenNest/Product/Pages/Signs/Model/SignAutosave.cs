#nullable enable
using System;
using System.IO;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Work that was on screen and not yet saved as an order.</summary>
/// <param name="OrderNumber">The order it changes, or null for a new one.</param>
public sealed record UnsavedSigns(SignInput Input, string? OrderNumber, DateTime SavedAt);

/// <summary>Keeps a copy of unsaved work, so a power cut costs a few seconds.</summary>
public sealed class SignAutosave(ShopFolder folder)
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly string path = Path.Combine(folder.Root, "nhap-lam-bien.json");
    private SignInput? kept;

    /// <summary>What the last run left behind, or null.</summary>
    public UnsavedSigns? Find() =>
        SmallFile.Read<UnsavedSigns>(path) is { Input.Items.Count: > 0 } found ? found : null;

    /// <summary>Writes only when something changed since the last time.</summary>
    public bool Keep(SignInput input, string? orderNumber, DateTime now)
    {
        if (ReferenceEquals(input, kept))
            return true;
        if (!SmallFile.Write(path, new UnsavedSigns(input, orderNumber, now)))
            return false;
        kept = input;
        return true;
    }

    /// <summary>Puts back work from an earlier day that nobody has answered for yet.</summary>
    public void PutBack(UnsavedSigns left) => SmallFile.Write(path, left);

    public void Forget()
    {
        kept = null;
        SmallFile.Delete(path);
    }
}
