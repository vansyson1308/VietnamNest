using Clipper2Lib;
using OpenNest;
using OpenNest.Converters;
using OpenNest.Geometry;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Cutting;

/// <summary>Sheets read from a layout made by hand, and why some cannot be cut from a file.</summary>
public sealed record HandSheets(IReadOnlyList<CutSheet> Sheets, IReadOnlyList<Notice> Notices)
{
    public bool CanExport => Sheets.Count > 0 && Notices.All(notice => notice.Level != NoticeLevel.Problem);
}

/// <summary>
/// Turns the plates of the original nesting window into sheets the shop's machine files are written from.
/// Pieces keep the outline of their drawing: lead-ins and cut-offs planned for a US control stay behind,
/// because the machine's own software adds its lead-ins.
/// </summary>
public static class HandLayout
{
    private const double MmPerInch = 25.4;

    // Finer than the files' own tolerance, so a round hole comes out as an arc again.
    private const double ChordMm = 0.005;

    /// <param name="plates">The plates with their numbers in the nest. Empty ones are passed over.</param>
    public static HandSheets Read(Nest nest, IReadOnlyList<(int Number, Plate Plate)> plates)
    {
        ArgumentNullException.ThrowIfNull(nest);
        ArgumentNullException.ThrowIfNull(plates);
        var scale = nest.Units == Units.Millimeters ? 1 : MmPerInch;
        var filled = plates.Where(item => item.Plate.Parts.Any(part => part.IsProduced)).ToList();
        if (filled.Count == 0)
            return new HandSheets([], [Problem("Bản xếp chưa có chi tiết nào. Xếp chi tiết lên tấm trước.")]);
        var notices = new List<Notice>();
        var pieces = new Dictionary<Drawing, CutPart>(ReferenceEqualityComparer.Instance);
        var sheets = filled.Select(item => SheetOf(item.Number, item.Plate)).ToList();
        return new HandSheets(sheets, notices.DistinctBy(notice => notice.Text).ToList());

        CutSheet SheetOf(int number, Plate plate)
        {
            var box = plate.BoundingBox(includeParts: false);
            var origin = new PointD(box.X * scale, box.Y * scale);
            var placed = plate.Parts.Where(part => part.IsProduced).Select(part => new PlacedPart(
                PieceOf(part.BaseDrawing), part.Location.X * scale - origin.x, part.Location.Y * scale - origin.y,
                part.Rotation)).ToList();
            var sheet = new CutSheet(number, StockOf(number, plate), placed);
            notices.AddRange(NoticesOn(plate, sheet));
            return sheet;
        }

        CutPart PieceOf(Drawing drawing)
        {
            if (pieces.TryGetValue(drawing, out var known))
                return known;
            var outline = new DrawnOutline(drawing, scale);
            notices.AddRange(outline.Notices);
            return pieces[drawing] = new CutPart
            {
                Id = $"chi-tiet-{pieces.Count + 1}",
                Name = drawing.Name,
                Shape = outline.Shape,
                Marks = outline.Marks,
                MaterialId = "",
            };
        }

        SheetStock StockOf(int number, Plate plate) => new()
        {
            Id = $"tam-{number}",
            Name = NameOf(nest, plate, scale),
            MaterialId = "",
            LengthMm = Math.Round(plate.Size.Length * scale, 4),
            WidthMm = Math.Round(plate.Size.Width * scale, 4),
            Outline = plate.Outline?.Material(new Vector(0, 0)) is { } material
                ? Region.From(Clipper.ScalePaths(material, scale))
                : null,
        };
    }

    /// <summary>Bit, speed and depth to begin a test cut with, for the nest's material.</summary>
    public static RouterSettings StartingRouter(Nest nest)
    {
        var name = nest.Material?.Name ?? "";
        var thickness = nest.Thickness * (nest.Units == Units.Millimeters ? 1 : MmPerInch);
        return RouterStarts.For(new SheetMaterial
        {
            Id = "",
            Name = name,
            Family = FileNameHints.Read(name).Family ?? MaterialFamily.Other,
            ThicknessMm = thickness > 0 ? thickness : 1,
        }, RouterZero.SheetTop);
    }

    private static string NameOf(Nest nest, Plate plate, double scale)
    {
        var size = $"{PriceText.Number(plate.Size.Width * scale)} x {PriceText.Number(plate.Size.Length * scale)} mm";
        var material = nest.Material?.Name ?? "";
        var copies = plate.Quantity > 1 ? $", cắt {plate.Quantity} tấm giống nhau" : "";
        return (material.Length > 0 ? $"{material}, {size}" : size) + copies;
    }

    private static IEnumerable<Notice> NoticesOn(Plate plate, CutSheet sheet)
    {
        if (plate.CommonLines.Count > 0)
        {
            yield return Problem($"Tấm {sheet.Number} có chi tiết cắt chung cạnh, file này chưa ghi được. "
                + "Vào Tấm, Sắp xếp, bỏ cắt chung cạnh rồi xuất lại.");
        }
        if (sheet.Parts.Any(part => !StaysOn(part.OnSheet(), sheet.Stock)))
            yield return Problem($"Tấm {sheet.Number} có chi tiết nằm ra ngoài tấm. Kéo vào trong rồi xuất lại.");
        if (plate.CutOffs.Count > 0)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"Tấm {sheet.Number} có đường cắt rời phần thừa. File này không có đường đó, chỉ có chi tiết.");
        }
    }

    private static bool StaysOn(Region shape, SheetStock stock) =>
        shape.MinX >= -LayoutCheck.Tolerance && shape.MinY >= -LayoutCheck.Tolerance
        && shape.MaxX <= stock.LengthMm + LayoutCheck.Tolerance && shape.MaxY <= stock.WidthMm + LayoutCheck.Tolerance;

    private static Notice Problem(string text) => new(NoticeLevel.Problem, text);

    /// <summary>What a drawing cuts and marks, in millimeters about its own origin.</summary>
    private sealed class DrawnOutline
    {
        public DrawnOutline(Drawing drawing, double scale)
        {
            var moves = ConvertProgram.ToGeometry(drawing.Program)
                .Where(move => move.Layer != SpecialLayers.Rapid && !IsLead(move.Layer)).ToList();
            var lines = moves.ToLookup(move => SpecialLayers.IsMark(move.Layer));
            var chains = ShapeBuilder.GetShapes(lines[false]);
            Shape = Region.From(new PathsD(chains.Where(chain => chain.IsClosed()).Select(chain => Path(chain, scale))),
                FillRule.EvenOdd);
            Marks = ShapeBuilder.GetShapes(lines[true])
                .Select(chain => new MarkPath(Path(chain, scale), chain.IsClosed()))
                .ToList();
            Notices = NoticesOf(drawing.Name, chains, moves).ToList();
        }

        public Region Shape { get; }
        public IReadOnlyList<MarkPath> Marks { get; }
        public IReadOnlyList<Notice> Notices { get; }

        private static bool IsLead(Layer layer) => layer == SpecialLayers.Leadin || layer == SpecialLayers.Leadout;

        private IEnumerable<Notice> NoticesOf(string name, List<OpenNest.Geometry.Shape> chains, List<Entity> moves)
        {
            var open = chains.Count(chain => !chain.IsClosed());
            if (open > 0)
            {
                yield return Problem($"{name} có {open} nét cắt hở, file này chỉ ghi được hình khép kín. "
                    + "Sửa bản vẽ cho kín rồi xuất lại.");
            }
            else if (moves.Any(move => move.Layer == SpecialLayers.Tab || move.Layer == SpecialLayers.DisplayPerimeter))
            {
                yield return Problem($"{name} có cạnh để nguyên không cắt, file này sẽ cắt đứt cả cạnh đó. "
                    + "Bỏ phần giữ lại trong bản vẽ rồi xuất lại.");
            }
            else if (Shape.IsEmpty)
            {
                yield return Problem($"{name} không có hình nào để cắt. Bỏ khỏi tấm rồi xuất lại.");
            }
        }

        /// <summary>The corners once around: the start of a closed chain is not repeated at its end.</summary>
        private static PathD Path(OpenNest.Geometry.Shape chain, double scale)
        {
            var points = new PathD(chain.ToPolygonWithTolerance(ChordMm / scale).Vertices.Select(point =>
                new PointD(point.X * scale, point.Y * scale)));
            if (points.Count > 2 && Same(points[0], points[^1]))
                points.RemoveAt(points.Count - 1);
            return points;
        }

        private static bool Same(PointD a, PointD b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) < 1e-6;
    }
}
