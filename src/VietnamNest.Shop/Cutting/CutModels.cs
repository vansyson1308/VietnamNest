using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting;

/// <summary>What a path is for. Exporters give each kind its own layer and color.</summary>
public enum PathUse
{
    /// <summary>Cut through.</summary>
    Cut,

    /// <summary>Engrave or mark on the surface: LED positions, bend marks, part names.</summary>
    Engrave,

    /// <summary>Helps the worker only and is never cut: sheet outline, notes.</summary>
    Guide,
}

/// <summary>An open or closed line to engrave on a part, in the part's own coordinates.</summary>
public sealed record MarkPath(PathD Points, bool Closed);

/// <summary>One flat piece to cut, at its true finished size. Exports never add kerf; the machine does.</summary>
public sealed record CutPart
{
    /// <summary>Unique within a job, for example "A-mat-1".</summary>
    public required string Id { get; init; }

    /// <summary>What the worker reads, for example "Mặt chữ Ế, dấu sắc".</summary>
    public required string Name { get; init; }

    public required Region Shape { get; init; }

    public IReadOnlyList<MarkPath> Marks { get; init; } = [];

    public int Quantity { get; init; } = 1;

    /// <summary>The <see cref="Pricing.SheetMaterial.Id"/> it is cut from.</summary>
    public required string MaterialId { get; init; }

    /// <summary>The color to buy when the material comes in many; empty when the material says enough.</summary>
    public string Color { get; init; } = "";

    /// <summary>False keeps the piece as drawn: brushed or printed sheets.</summary>
    public bool MayTurn { get; init; } = true;
}

/// <summary>A sheet size that may be used, or one offcut on the shelf.</summary>
public sealed record SheetStock
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string MaterialId { get; init; }

    /// <summary>As <see cref="CutPart.Color"/>.</summary>
    public string Color { get; init; } = "";

    /// <summary>Along X on the machine: the long side, for example 2440.</summary>
    public required double LengthMm { get; init; }

    /// <summary>Along Y on the machine: the short side, for example 1220.</summary>
    public required double WidthMm { get; init; }

    /// <summary>How many there are; null when more can be bought.</summary>
    public int? Quantity { get; init; }

    public long PriceVnd { get; init; }

    /// <summary>The offcut's <see cref="Orders.Offcut.Id"/>, or null for a full sheet.</summary>
    public string? OffcutId { get; init; }

    /// <summary>The true outline of an offcut that is not a rectangle, its bounds starting at (0, 0).</summary>
    public Region? Outline { get; init; }
}

/// <summary>A part on a sheet: turned about the part's origin, then moved.</summary>
public sealed record PlacedPart(CutPart Part, double X, double Y, double Radians)
{
    /// <summary>The shape in sheet coordinates.</summary>
    public Region OnSheet() => Part.Shape.Rotate(Radians).Move(X, Y);

    public PointD Place(PointD point)
    {
        var (sin, cos) = Math.SinCos(Radians);
        return new PointD(point.x * cos - point.y * sin + X, point.x * sin + point.y * cos + Y);
    }
}

/// <summary>One physical sheet with its parts. Coordinates start at the sheet's lower left corner.</summary>
public sealed record CutSheet(int Number, SheetStock Stock, IReadOnlyList<PlacedPart> Parts)
{
    public double SheetArea => Stock.Outline?.Area ?? Stock.LengthMm * Stock.WidthMm;
    public double PartArea => Parts.Sum(part => part.Part.Shape.Area);

    /// <summary>Share of the sheet that becomes parts, 0 to 1.</summary>
    public double Usage => SheetArea <= 0 ? 0 : PartArea / SheetArea;

    public double CutLengthMm => Parts.Sum(part => part.Part.Shape.Perimeter);
    public int PierceCount => Parts.Sum(part => part.Part.Shape.Paths.Count);
}

/// <summary>A part that did not fit, with how many copies were left out.</summary>
public sealed record UnplacedPart(CutPart Part, int Quantity, string Reason);

/// <summary>The sheets to cut for one material, in one color.</summary>
public sealed record CutPlan(string MaterialId, IReadOnlyList<CutSheet> Sheets, IReadOnlyList<UnplacedPart> Unplaced)
{
    /// <summary>As <see cref="CutPart.Color"/>.</summary>
    public string Color { get; init; } = "";

    public bool IsComplete => Unplaced.Count == 0;
    public double CutLengthMm => Sheets.Sum(sheet => sheet.CutLengthMm);
    public int PierceCount => Sheets.Sum(sheet => sheet.PierceCount);
}
