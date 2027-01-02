#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>Which pieces of the shelf to show, and in what words.</summary>
internal static class ShelfList
{
    private const int MostUsed = 300;

    /// <summary>Free and held pieces by material then size, or used ones, last used first.</summary>
    public static IReadOnlyList<ShelfPiece> Pick(OffcutShelf shelf, PriceBook prices, string? materialId,
        string search, bool showsUsed)
    {
        var pieces = shelf.Items.Where(item => item.UsedAt is not null == showsUsed)
            .Where(item => materialId is null || item.MaterialId == materialId)
            .Select(item =>
                new ShelfPiece(item, SheetColors.NameOf(NameOf(item.MaterialId, prices), item.Color),
                    OffcutStore.ToStock(item, prices).PriceVnd))
            .Where(piece => PlainText.Matches(
                $"{piece.Offcut.Code} {piece.Material} {piece.Offcut.Shelf} {piece.Offcut.FromOrder}", search));
        return (showsUsed
            ? pieces.OrderByDescending(piece => piece.Offcut.UsedAt).Take(MostUsed)
            : pieces.OrderBy(piece => piece.Material, StringComparer.CurrentCulture)
                .ThenByDescending(piece => piece.Offcut.Shape.Area)).ToList();
    }

    /// <summary>Materials that have at least one piece on the shelf.</summary>
    public static IReadOnlyList<(string Id, string Name)> Materials(OffcutShelf shelf, PriceBook prices) => shelf.Items
        .Select(item => item.MaterialId).Distinct().Select(id => (id, NameOf(id, prices)))
        .OrderBy(material => material.Item2, StringComparer.CurrentCulture).ToList();

    public static string StateOf(Offcut item)
    {
        if (item.UsedAt is { } used)
            return item.ReservedBy is { } by ? $"Dùng cho {by}, {used:dd/MM/yyyy}" : $"Đã bỏ kho {used:dd/MM/yyyy}";
        return item.ReservedBy is { } holder ? $"Giữ cho {holder}" : "Còn trống";
    }

    /// <summary>
    /// A rectangle, or an L with one corner missing. Null when a size is missing or the corner is as large
    /// as the piece.
    /// </summary>
    public static Region? ShapeOf(double? length, double? width, bool hasNotch, double? notchLength, double? notchWidth)
    {
        if (length is not { } x || width is not { } y)
            return null;
        var whole = Region.Rectangle(0, 0, x, y);
        if (!hasNotch)
            return whole;
        return notchLength is { } cutX && notchWidth is { } cutY && cutX < x && cutY < y
            ? whole.Subtract(Region.Rectangle(x - cutX, y - cutY, cutX, cutY))
            : null;
    }

    private static string NameOf(string materialId, PriceBook prices) => prices.Material(materialId)?.Name
        ?? materialId;
}
