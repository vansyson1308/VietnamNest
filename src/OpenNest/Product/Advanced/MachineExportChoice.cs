#nullable enable
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Cutting.Export;

namespace OpenNest.Product.Advanced;

/// <summary>The machine, its settings and the folder last used from the nesting window.</summary>
public sealed record MachineExportChoice
{
    private static string SavedPath => AppDataDirectory.Combine("xuat-xep-tam.json");

    public string FormatId { get; init; } = "";
    public bool LongSideAlongY { get; init; }
    public string Folder { get; init; } = "";

    /// <summary>Null until the shop has said where its worker sets Z0.</summary>
    public RouterSettings? Router { get; init; }

    internal static MachineExportChoice Load() => SmallFile.Read<MachineExportChoice>(SavedPath) ?? new();

    internal void Save() => SmallFile.Write(SavedPath, this);
}
