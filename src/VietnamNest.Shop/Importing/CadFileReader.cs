using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using Clipper2Lib;
using CSMath;
using OpenNest.IO;
using VietnamNest.Shop.Signs;
using Path = ACadSharp.Entities.Hatch.BoundaryPath;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Reads DXF and DWG as CAD shows them: blocks placed, layers that are off left out. OpenNest's own
/// reader is made for single metal parts; it skips blocks and straightens the arcs of polylines.
/// </summary>
internal sealed class CadFileReader
{
    private const string LayerZero = "0";
    private const string NoPlotLayer = "Defpoints";

    private static readonly Regex TypedNumber = new(@"^\D{0,3}(\d+(?:[.,]\d+)?)\s*(?:mm)?$",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly string[] HelpLineTypes =
        ["CENTER", "HIDDEN", "DASH", "PHANTOM", "DOT", "DIVIDE", "BORDER", "ACAD_ISO"];

    private static readonly HashSet<string> Pictures = ["IMAGE", "OLEFRAME", "OLE2FRAME", "PDFUNDERLAY"];

    /// <summary>Parts of other objects, and help for the reader of the drawing.</summary>
    private static readonly HashSet<string> NeverCut =
    [
        "SECTION", "ENDSEC", "EOF", "BLOCK", "ENDBLK", "VERTEX", "SEQEND", "ATTRIB", "ATTDEF", "POINT", "RAY", "XLINE",
        "LEADER", "MULTILEADER", "MLEADER", "TOLERANCE", "VIEWPORT", "WIPEOUT", "DIMENSION", "ARC_DIMENSION",
        "LARGE_RADIAL_DIMENSION", "LIGHT",
    ];

    private readonly RawDrawing drawing;

    // The library hands over a hatch's angles as the file has them: degrees in DXF, radians in DWG.
    private readonly double hatchAngle;
    private readonly bool isDwg;
    private int copies;

    private CadFileReader(RawDrawing drawing, bool isDwg)
    {
        this.drawing = drawing;
        this.isDwg = isDwg;
        hatchAngle = isDwg ? 1 : Math.PI / 180;
    }

    public static void Read(Stream file, bool isDwg, RawDrawing drawing)
    {
        var document = Open(file, isDwg, drawing);
        var unit = document.Header.InsUnits;
        drawing.MmPerUnit = drawing.Settings.MmPerUnit ?? 1;
        if (UnitNames.TryGetValue(unit, out var stated))
        {
            drawing.StatedUnit = stated.Name;
            drawing.StatedMmPerUnit = stated.Mm;
        }
        drawing.SizeIsStated = drawing.Settings.MmPerUnit != null || unit == UnitsType.Millimeters;

        // Saved as DWG 2000, some blocks were found to go missing when read back.
        if (isDwg && document.Header.Version <= ACadVersion.AC1015)
            drawing.Notices.Add(new Notice(NoticeLevel.Warning,
                "File DWG lưu bản 2000 hoặc cũ hơn có thể đọc thiếu block. So lại số hình với bản khách xem, "
                + "hoặc xin file DXF."));

        var reader = new CadFileReader(drawing, isDwg);
        var place = Affine.Scale(drawing.ScaleToMm, drawing.ScaleToMm);
        reader.Walk(Dxf.DrawingEntities(document), new Placement(place, null, "", 0));
    }

    private static readonly Dictionary<UnitsType, (string Name, double Mm)> UnitNames = new()
    {
        [UnitsType.Inches] = ("inch", 25.4),
        [UnitsType.Feet] = ("foot", 304.8),
        [UnitsType.Millimeters] = ("mm", 1),
        [UnitsType.Centimeters] = ("cm", 10),
        [UnitsType.Decimeters] = ("dm", 100),
        [UnitsType.Meters] = ("m", 1000),
    };

    /// <summary>Where a block's contents land, and what they take over from the insert that places them.</summary>
    private readonly record struct Placement(Affine Map, Layer? Layer, string Color, int Depth);

    private static CadDocument Open(Stream file, bool isDwg, RawDrawing drawing)
    {
        if (isDwg)
        {
            using var dwg = new DwgReader(file);
            dwg.Configuration.KeepUnknownEntities = true;
            dwg.OnNotification += Watch;
            return dwg.Read();
        }

        // The cache it would clear is shared with files being read at the same time.
        using var dxf = new DxfReader(DxfText.Mend(file, out var objects));
        dxf.Configuration.ClearCache = false;
        dxf.Configuration.KeepUnknownEntities = true;
        dxf.OnNotification += Watch;
        var document = dxf.Read();
        NoteLostObjects(document, objects, drawing);
        return document;

        // The library goes on after an object it cannot read, and says so only here.
        void Watch(object sender, NotificationEventArgs note)
        {
            if (note.NotificationType == NotificationType.Error)
                drawing.Skip("chỗ hỏng trong file. So lại hình với bản khách xem");
        }
    }

    /// <summary>
    /// The library leaves out objects it does not know without a word, so those in the file are counted against
    /// those it hands over.
    /// </summary>
    private static void NoteLostObjects(CadDocument document, IReadOnlyDictionary<string, int> objects,
        RawDrawing drawing)
    {
        var read = document.BlockRecords.SelectMany(block => block.Entities)
            .GroupBy(entity => entity.ObjectName).ToDictionary(group => group.Key, group => group.Count());
        foreach (var (name, count) in objects)
        {
            if (NeverCut.Contains(name))
                continue;
            for (var lost = count - read.GetValueOrDefault(name); lost > 0; lost--)
            {
                if (Pictures.Contains(name))
                    drawing.Images++;
                else
                    drawing.Skip($"đối tượng {name} không đọc được. Trong CAD dùng lệnh Explode rồi lưu lại");
            }
        }
    }

    private void Walk(IEnumerable<Entity> entities, Placement at)
    {
        drawing.CheckDepth(at.Depth);
        foreach (var entity in entities)
        {
            if (IsHidden(entity, at))
                continue;
            switch (entity)
            {
                case Insert insert:
                    Place(insert, at);
                    break;
                case AttributeDefinition when at.Depth > 0:
                    // The insert carries the filled-in text.
                    break;
                case TextEntity text:
                    drawing.AddText(DxfText.Unescape(text.Value ?? ""));
                    break;
                case MText text:
                    drawing.AddText(PlainText(text.Value ?? ""));
                    break;
                case Dimension dimension:
                    ReadDimension(dimension);
                    break;
                case RasterImage or PdfUnderlay:
                    drawing.Images++;
                    break;
                case Solid3D or Face3D or Mesh or PolyfaceMesh:
                    drawing.Skip("khối 3D. Xuất lại bản vẽ phẳng 2D nếu đó là hình cần cắt");
                    break;
                case ProxyEntity or UnknownEntity:
                    drawing.Skip("đối tượng lạ không đọc được. Trong CAD dùng lệnh Explode rồi lưu lại");
                    break;
                default:
                    Draw(entity, at);
                    break;
            }
        }
    }

    private bool IsHidden(Entity entity, Placement at)
    {
        var layer = LayerOf(entity, at);
        if (entity is Insert ? IsFrozen(layer) : IsFrozen(layer) || layer?.IsOn == false)
        {
            drawing.SkipHidden(NameOf(layer));
            return true;
        }
        if (string.Equals(layer?.Name, NoPlotLayer, StringComparison.OrdinalIgnoreCase))
        {
            // Dimensions leave their measuring points there, which are nothing to tell about.
            if (entity is not Point)
                drawing.Skip("nét trên lớp Defpoints, lớp này CAD không in. Nếu cần cắt thì chuyển sang lớp khác");
            return true;
        }
        if (entity.IsInvisible)
            drawing.SkipHidden("nét bị ẩn");
        return entity.IsInvisible;
    }

    private static string NameOf(Layer? layer) => DxfText.Unescape(layer?.Name ?? "");

    private static bool IsFrozen(Layer? layer) => layer?.Flags.HasFlag(LayerFlags.Frozen) == true;

    // As in CAD, what a block draws on layer 0 is on its insert's layer.
    private static Layer? LayerOf(Entity entity, Placement at) =>
        at.Layer != null && (entity.Layer == null || entity.Layer.Name == LayerZero) ? at.Layer : entity.Layer;

    private void Place(Insert insert, Placement at)
    {
        foreach (var attribute in insert.Attributes.Where(attribute => !attribute.IsInvisible))
            drawing.AddText(DxfText.Unescape(attribute.Value ?? ""));

        var block = insert.Block;
        if (block == null)
        {
            drawing.Skip("block không có nội dung trong file. So lại hình với bản khách xem");
            return;
        }
        if (!string.IsNullOrEmpty(block.BlockEntity?.XRefPath))
        {
            drawing.Skip($"bản vẽ tham chiếu ngoài (\"{DxfText.Unescape(block.Name)}\"). "
                + "Gộp vào file (lệnh XREF, Bind) rồi lưu lại");
            return;
        }

        var inside = at with { Layer = LayerOf(insert, at), Color = ColorOf(insert, at), Depth = at.Depth + 1 };
        var origin = block.BlockEntity?.BasePoint ?? XYZ.Zero;
        for (var row = 0; row < Math.Max(1, (int)insert.RowCount); row++)
        {
            for (var column = 0; column < Math.Max(1, (int)insert.ColumnCount); column++)
            {
                if (++copies > drawing.Settings.Limits.MaxPaths)
                    throw new ImportStoppedException("File có quá nhiều block. Xóa bớt phần không cắt rồi lưu lại.");
                var map = at.Map
                    .After(Flat(insert.Normal, insert.InsertPoint.Z))
                    .After(Affine.Move(insert.InsertPoint.X, insert.InsertPoint.Y))
                    .After(Affine.Turn(insert.Rotation))
                    .After(Affine.Move(column * insert.ColumnSpacing, row * insert.RowSpacing))
                    .After(Affine.Scale(insert.XScale, insert.YScale))
                    .After(Affine.Move(-origin.X, -origin.Y));
                Walk(block.Entities, inside with { Map = map });
            }
        }
    }

    private void Draw(Entity entity, Placement at)
    {
        switch (entity)
        {
            case Line line:
                var (from, to) = (line.StartPoint, line.EndPoint);
                Add([at.Map.Apply(from.X, from.Y), at.Map.Apply(to.X, to.Y)], false, false, entity, at);
                break;
            case Arc arc:
                var sweep = arc.EndAngle - arc.StartAngle;
                while (sweep <= 1e-12)
                    sweep += Math.Tau;
                AddArc(arc, arc.StartAngle, sweep, at);
                break;
            case Circle circle:
                AddArc(circle, 0, Math.Tau, at);
                break;
            case Ellipse ellipse:
                AddEllipse(ellipse, at);
                break;
            case LwPolyline polyline:
                NoteWidth(polyline.Vertices.Select(vertex => Math.Max(vertex.StartWidth, vertex.EndWidth))
                    .Append(polyline.ConstantWidth).Max(), at);
                var plane = at.Map.After(Flat(polyline.Normal, polyline.Elevation));
                AddPolyline(polyline.Vertices.Select(v => (new PointD(v.Location.X, v.Location.Y), v.Bulge)).ToList(),
                    polyline.IsClosed, entity, at with { Map = plane });
                break;
            case Polyline polyline:
                AddOldPolyline(polyline, at);
                break;
            case Spline spline:
                AddSpline(spline, at);
                break;
            case Solid solid:
                var flat = at.Map.After(Flat(solid.Normal, solid.FirstCorner.Z));
                XYZ[] corners = [solid.FirstCorner, solid.SecondCorner, solid.FourthCorner, solid.ThirdCorner];
                Add(new PathD(corners.Select(corner => flat.Apply(corner.X, corner.Y))), true, false, entity, at, true);
                break;
            case Hatch hatch:
                AddHatch(hatch, at);
                break;
            case MLine:
                drawing.Skip("nét đôi (MLINE). Trong CAD dùng lệnh Explode rồi lưu lại");
                break;
            case Point or Ray or XLine or Leader or MultiLeader or Tolerance or Viewport or Wipeout:
                // They help to draw or to read the drawing and are never an edge.
                break;
            default:
                drawing.Skip($"đối tượng {entity.ObjectName} không đọc được. Trong CAD dùng lệnh Explode rồi lưu lại");
                break;
        }
    }

    // A wide line shows two edges on screen, and a filled ring (DONUT) is nothing but a wide circle.
    private void NoteWidth(double width, Placement at)
    {
        if (width > 0)
            drawing.NoteWideLine(width * at.Map.Direct(1, 0).Length());
    }

    private void AddArc(Circle circle, double start, double sweep, Placement at)
    {
        var map = at.Map.After(Flat(circle.Normal, circle.Center.Z));
        var center = map.Apply(circle.Center.X, circle.Center.Y);
        var (u, v) = (map.Direct(circle.Radius, 0), map.Direct(0, circle.Radius));
        AddRound(center, u, v, start, sweep, circle, at);
    }

    // An ellipse is stored in the drawing's own axes, unlike a circle.
    private void AddEllipse(Ellipse ellipse, Placement at)
    {
        var major = ellipse.MajorAxisEndPoint;
        var minor = XYZ.Cross(ellipse.Normal, major);
        var start = ellipse.StartParameter;
        var sweep = ellipse.EndParameter - start;
        while (sweep <= 1e-12)
            sweep += Math.Tau;
        AddRound(at.Map.Apply(ellipse.Center.X, ellipse.Center.Y), at.Map.Direct(major.X, major.Y),
            at.Map.Direct(minor.X * ellipse.RadiusRatio, minor.Y * ellipse.RadiusRatio), start, sweep, ellipse, at);
    }

    private void AddRound(PointD center, PointD u, PointD v, double start, double sweep, Entity entity, Placement at)
    {
        if (sweep >= Math.Tau - 1e-9)
        {
            Add(drawing.Curves.Ring(center, u, v), true, true, entity, at);
            return;
        }
        var path = new PathD();
        drawing.Curves.Ellipse(path, center, u, v, start, start + sweep);
        Add(path, false, true, entity, at);
    }

    private void AddOldPolyline(Polyline polyline, Placement at)
    {
        NoteWidth(polyline.Vertices.Select(vertex => Math.Max(vertex.StartWidth, vertex.EndWidth))
            .Append(Math.Max(polyline.StartWidth, polyline.EndWidth)).Max(), at);

        // A fitted polyline keeps its first, unfitted corners for editing only.
        var vertices = polyline.Vertices
            .Where(vertex => !vertex.Flags.HasFlag(VertexFlags.SplineFrameControlPoint))
            .Select(vertex => (new PointD(vertex.Location.X, vertex.Location.Y), vertex.Bulge))
            .ToList();
        var map = polyline is Polyline3D ? at.Map : at.Map.After(Flat(polyline.Normal, polyline.Elevation));
        AddPolyline(vertices, polyline.IsClosed, polyline, at with { Map = map });
    }

    private void AddPolyline(List<(PointD Point, double Bulge)> vertices, bool closed, Entity entity, Placement at) =>
        Add(Chords(vertices, closed, at.Map), closed, vertices.Any(vertex => vertex.Bulge != 0), entity, at);

    private PathD Chords(List<(PointD Point, double Bulge)> vertices, bool closed, Affine map)
    {
        var path = new PathD();
        for (var i = 0; i < (closed ? vertices.Count : vertices.Count - 1); i++)
        {
            var (from, bulge) = vertices[i];
            drawing.Curves.Bulge(path, from, vertices[(i + 1) % vertices.Count].Point, bulge, map);
        }
        return path;
    }

    private void AddSpline(Spline spline, Placement at)
    {
        var path = new PathD();
        SplineChords(path, spline.ControlPoints, spline.Knots, spline.Weights, spline.Degree, spline.FitPoints,
            spline.IsClosed, at.Map);
        Add(path, spline.IsClosed, true, spline, at);
    }

    private void SplineChords(PathD path, List<XYZ> controls, List<double> knots, List<double>? weights, int degree,
        List<XYZ> fitPoints, bool closed, Affine map)
    {
        var places = controls.Select(point => map.Apply(point.X, point.Y)).ToList();
        if (degree is >= 1 and <= 25 && places.Count > degree && knots.Count == places.Count + degree + 1)
        {
            var usable = weights?.Count == places.Count && weights.All(weight => weight > 0) ? weights : null;
            drawing.Curves.Spline(path, places, knots, usable, degree);
            return;
        }

        var points = (fitPoints.Count > 1 ? fitPoints : controls).Select(p => map.Apply(p.X, p.Y)).ToList();
        if (points.Count < 2)
            return;
        drawing.Curves.Through(path, points, closed);
        drawing.Skip("đường cong thiếu dữ liệu, được vẽ lại gần đúng qua các điểm. So lại hình trước khi cắt");
    }

    private void AddHatch(Hatch hatch, Placement at)
    {
        var map = at.Map.After(Flat(hatch.Normal, hatch.Elevation));
        foreach (var boundary in hatch.Paths)
        {
            // From a DXF the library loses half of an ellipse's long axis.
            if (!isDwg && boundary.Edges.Any(edge => edge is Path.Ellipse))
            {
                drawing.Skip("vùng tô (hatch) có cạnh elip. Nếu cần cắt thì vẽ nét viền quanh vùng đó");
                continue;
            }

            var path = new PathD();
            foreach (var edge in boundary.Edges)
                AddEdge(path, edge, map);
            Add(path, true, true, hatch, at, true);
        }
    }

    private void AddEdge(PathD path, Path.Edge edge, Affine map)
    {
        switch (edge)
        {
            case Path.Polyline polyline:
                var vertices = polyline.Vertices.Select(v => (new PointD(v.X, v.Y), v.Z)).ToList();
                path.AddRange(Chords(vertices, true, map));
                break;
            case Path.Line line:
                CurveFlattener.Add(path, map.Apply(line.Start.X, line.Start.Y));
                CurveFlattener.Add(path, map.Apply(line.End.X, line.End.Y));
                break;
            case Path.Arc arc:
                HatchArc(path, map.Apply(arc.Center.X, arc.Center.Y), map.Direct(arc.Radius, 0),
                    map.Direct(0, arc.Radius), arc.StartAngle, arc.EndAngle, arc.CounterClockWise);
                break;
            case Path.Ellipse ellipse:
                var (major, ratio) = (ellipse.MajorAxisEndPoint, ellipse.MinorToMajorRatio);
                HatchArc(path, map.Apply(ellipse.Center.X, ellipse.Center.Y), map.Direct(major.X, major.Y),
                    map.Direct(-major.Y * ratio, major.X * ratio), ellipse.StartAngle, ellipse.EndAngle,
                    ellipse.CounterClockWise);
                break;
            case Path.Spline spline:
                // The third number of a hatch spline's control point is its weight.
                SplineChords(path, spline.ControlPoints, spline.Knots,
                    spline.Rational ? spline.ControlPoints.Select(point => point.Z).ToList() : null, spline.Degree,
                    spline.FitPoints.Select(point => new XYZ(point.X, point.Y, 0)).ToList(), false, map);
                break;
        }
    }

    // A clockwise hatch arc gives its angles measured clockwise.
    private void HatchArc(PathD path, PointD center, PointD u, PointD v, double start, double end,
        bool counterClockwise)
    {
        (start, end) = (start * hatchAngle, end * hatchAngle);
        while (end <= start + 1e-9)
            end += Math.Tau;
        end = Math.Min(end, start + Math.Tau);
        var turn = counterClockwise ? 1 : -1;
        drawing.Curves.Ellipse(path, center, u, v, turn * start, turn * end);
    }

    private void Add(PathD path, bool closed, bool curve, Entity entity, Placement at, bool fill = false) =>
        drawing.Add(new DrawnPath(path, closed, NameOf(LayerOf(entity, at)), ColorOf(entity, at))
        {
            IsCurve = curve,
            FromFill = fill,
            IsDashed = !fill && IsHelpLine(entity, at),
        });

    private static bool IsHelpLine(Entity entity, Placement at)
    {
        var name = entity.LineType?.Name ?? "";
        if (name.Length == 0 || name.Equals("ByLayer", StringComparison.OrdinalIgnoreCase))
            name = LayerOf(entity, at)?.LineType?.Name ?? "";
        return HelpLineTypes.Any(type => name.Contains(type, StringComparison.OrdinalIgnoreCase));
    }

    private static string ColorOf(Entity entity, Placement at)
    {
        var color = entity.Color;
        if (color.IsByBlock && at.Color.Length > 0)
            return at.Color;
        if (color.IsByLayer && LayerOf(entity, at) is { } layer)
            color = layer.Color;

        // Color 7 is black on paper and white on a dark screen.
        return color.IsByLayer || color.IsByBlock || !color.IsTrueColor && color.Index == 7
            ? "#000000"
            : $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    /// <summary>The plane an entity was drawn in, seen from above (AutoCAD's arbitrary axis rule).</summary>
    private static Affine Flat(XYZ normal, double elevation)
    {
        if (normal.X == 0 && normal.Y == 0 && normal.Z >= 0)
            return Affine.Identity;
        var length = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y + normal.Z * normal.Z);
        var up = new XYZ(normal.X / length, normal.Y / length, normal.Z / length);
        var across = Math.Abs(up.X) < 1.0 / 64 && Math.Abs(up.Y) < 1.0 / 64
            ? XYZ.Cross(XYZ.AxisY, up)
            : XYZ.Cross(XYZ.AxisZ, up);
        var size = Math.Sqrt(across.X * across.X + across.Y * across.Y + across.Z * across.Z);
        var x = new XYZ(across.X / size, across.Y / size, across.Z / size);
        var y = XYZ.Cross(up, x);
        return new Affine(x.X, x.Y, y.X, y.Y, up.X * elevation, up.Y * elevation);
    }

    private void ReadDimension(Dimension dimension)
    {
        if (dimension.IsAngular || dimension is DimensionOrdinate)
            return;
        var drawn = Math.Abs(dimension.Measurement);
        var text = PlainText(dimension.Text ?? "").Trim();
        if (drawn < 1e-6)
            return;
        if (text.Length == 0 || text.Contains("<>"))
        {
            var shown = dimension.Style?.LinearScaleFactor ?? 1;
            if (shown > 0)
                drawing.DimensionRatios.Add(shown);
            return;
        }

        var match = TypedNumber.Match(text);
        if (match.Success)
            drawing.DimensionRatios.Add(
                double.Parse(match.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) / drawn);
    }

    /// <summary>Takes the formatting codes out of a paragraph text.</summary>
    private static string PlainText(string text)
    {
        var plain = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '{' or '}')
                continue;
            if (text[i] != '\\' || i + 1 == text.Length)
            {
                plain.Append(text[i]);
                continue;
            }

            var code = text[++i];
            if (code is 'P' or '~')
                plain.Append(' ');
            else if (code is '\\' or '{' or '}')
                plain.Append(code);
            else if (code is 'U' && i + 5 < text.Length
                && int.TryParse(text.AsSpan(i + 2, 4), NumberStyles.HexNumber, null, out var letter))
            {
                plain.Append((char)letter);
                i += 5;
            }
            else if (code is not ('L' or 'l' or 'O' or 'o' or 'K' or 'k'))
                i = Math.Max(i, text.IndexOf(';', i) is var end and >= 0 ? end : i);
        }
        return plain.ToString();
    }
}
