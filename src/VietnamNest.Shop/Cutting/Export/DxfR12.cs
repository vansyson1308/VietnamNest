namespace VietnamNest.Shop.Cutting.Export;

/// <summary>
/// Writes an AutoCAD R12 (AC1009) drawing for software from before 2000. That version has no units and
/// no light polylines, so paths are either old polylines or separate lines and arcs that meet exactly.
/// </summary>
internal static class DxfR12
{
    public static string Write(CutDrawing drawing, bool separateLines)
    {
        var file = new DxfText();
        file.Add(0, "SECTION").Add(2, "HEADER");
        file.Add(9, "$ACADVER").Add(1, "AC1009");
        file.Add(9, "$INSBASE").Point(10, 0, 0, 0);
        file.Add(9, "$EXTMIN").Point(10, 0, 0, 0);
        file.Add(9, "$EXTMAX").Point(10, drawing.Width, drawing.Height, 0);
        file.Add(0, "ENDSEC");
        WriteTables(file);
        file.Add(0, "SECTION").Add(2, "BLOCKS").Add(0, "ENDSEC");
        file.Add(0, "SECTION").Add(2, "ENTITIES");
        foreach (var path in drawing.Paths)
            WritePath(file, path.Shape, DxfLayer.For(path.Use), separateLines);
        file.Add(0, "ENDSEC").Add(0, "EOF");
        return file.ToString();
    }

    private static void WriteTables(DxfText file)
    {
        file.Add(0, "SECTION").Add(2, "TABLES");
        file.Add(0, "TABLE").Add(2, "LTYPE").Add(70, 1);
        file.Add(0, "LTYPE").Add(2, "CONTINUOUS").Add(70, 0).Add(3, "Solid line").Add(72, 65).Add(73, 0).Add(40, 0.0);
        file.Add(0, "ENDTAB");
        file.Add(0, "TABLE").Add(2, "LAYER").Add(70, DxfLayer.All.Count + 1);
        foreach (var layer in DxfLayer.All.Prepend(new DxfLayer("0", 7)))
            file.Add(0, "LAYER").Add(2, layer.Name).Add(70, 0).Add(62, layer.Color).Add(6, "CONTINUOUS");
        file.Add(0, "ENDTAB").Add(0, "ENDSEC");
    }

    private static void WritePath(DxfText file, FittedPath path, DxfLayer layer, bool separateLines)
    {
        if (path.Circle is { } circle)
            Start(file, "CIRCLE", layer).Point(10, circle.X, circle.Y, 0).Add(40, circle.Radius);
        else if (separateLines || path is { Closed: false, Vertices: [{ Bulge: 0 }, _] })
            WriteSegments(file, path, layer);
        else if (path.Vertices.Count > 1)
            WritePolyline(file, path, layer);
    }

    private static DxfText Start(DxfText file, string type, DxfLayer layer) =>
        file.Add(0, type).Add(8, layer.Name).Add(62, layer.Color);

    private static void WritePolyline(DxfText file, FittedPath path, DxfLayer layer)
    {
        Start(file, "POLYLINE", layer).Add(66, 1).Point(10, 0, 0, 0).Add(70, path.Closed ? 1 : 0);
        foreach (var vertex in path.Vertices)
        {
            Start(file, "VERTEX", layer).Point(10, vertex.X, vertex.Y, 0);
            if (vertex.Bulge != 0)
                file.Add(42, vertex.Bulge);
        }
        Start(file, "SEQEND", layer);
    }

    private static void WriteSegments(DxfText file, FittedPath path, DxfLayer layer)
    {
        for (var i = 0; i < path.SegmentCount; i++)
        {
            var (from, to) = (path.Vertices[i], path.Vertices[(i + 1) % path.Vertices.Count]);
            if (from.Bulge == 0)
                Start(file, "LINE", layer).Point(10, from.X, from.Y, 0).Point(11, to.X, to.Y, 0);
            else
                WriteArc(file, from, to, layer);
        }
    }

    private static void WriteArc(DxfText file, FitVertex from, FitVertex to, DxfLayer layer)
    {
        var arc = ArcGeometry.Of(from, to);
        // An ARC always runs counter-clockwise, so a clockwise one is written from its end.
        var (first, last) = from.Bulge > 0 ? (from, to) : (to, from);
        Start(file, "ARC", layer).Point(10, arc.X, arc.Y, 0).Add(40, arc.Radius)
            .Add(50, AngleTo(first)).Add(51, AngleTo(last));

        double AngleTo(FitVertex vertex)
        {
            var degrees = Math.Atan2(vertex.Y - arc.Y, vertex.X - arc.X) * 180 / Math.PI;
            return degrees < 0 ? degrees + 360 : degrees;
        }
    }
}

/// <summary>The circle an arc between two corners lies on.</summary>
internal readonly record struct ArcGeometry(double X, double Y, double Radius)
{
    public static ArcGeometry Of(FitVertex from, FitVertex to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var bulge = from.Bulge;
        var offset = (1 - bulge * bulge) / (4 * bulge);
        var radius = Math.Sqrt(dx * dx + dy * dy) * (1 + bulge * bulge) / (4 * Math.Abs(bulge));
        return new ArcGeometry((from.X + to.X) / 2 - dy * offset, (from.Y + to.Y) / 2 + dx * offset, radius);
    }
}
