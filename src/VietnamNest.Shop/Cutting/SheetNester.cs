namespace VietnamNest.Shop.Cutting;

/// <summary>Lays pieces on sheets, one plan per material, and hands back only what measures right.</summary>
public static class SheetNester
{
    /// <summary>
    /// Plans every material in the order it first appears. Pieces that cannot be placed come back in
    /// <see cref="CutPlan.Unplaced"/> with the reason in Vietnamese.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; nothing is returned.</exception>
    public static IReadOnlyList<CutPlan> Plan(IReadOnlyList<CutPart> parts, IReadOnlyList<SheetStock> stock,
        NestSettings settings, IProgress<NestProgressNote>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(stock);
        ArgumentNullException.ThrowIfNull(settings);
        return parts.Where(part => part.Quantity > 0)
            .GroupBy(part => part.MaterialId)
            .Select(group => new MaterialNest(group.Key, group.ToList(),
                stock.Where(sheet => sheet.MaterialId == group.Key && sheet.Quantity is null or > 0).ToList(),
                settings, progress, token).Run())
            .ToList();
    }
}
