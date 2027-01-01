namespace VietnamNest.Shop.Cutting.Export;

/// <summary>
/// Writes an AutoCAD 2000 (AC1015) drawing in millimeters holding only LWPOLYLINE, LINE and CIRCLE,
/// with every table and dictionary that version requires.
/// </summary>
internal sealed class Dxf2000
{
    private readonly DxfText body = new();
    private readonly CutDrawing drawing;
    private string modelSpace = "";
    private string paperSpace = "";

    private Dxf2000(CutDrawing drawing) => this.drawing = drawing;

    public static string Write(CutDrawing drawing) => new Dxf2000(drawing).Write();

    private string Write()
    {
        WriteTables();
        WriteBlocks();
        WriteEntities();
        WriteObjects();
        // The header names a handle above all others, so it is written last and put first.
        var file = new DxfText();
        WriteHeader(file);
        file.Append(body);
        file.Add(0, "EOF");
        return file.ToString();
    }

    private void WriteHeader(DxfText file)
    {
        file.Add(0, "SECTION").Add(2, "HEADER");
        file.Add(9, "$ACADVER").Add(1, "AC1015");
        file.Add(9, "$DWGCODEPAGE").Add(3, "ANSI_1252");
        file.Add(9, "$INSBASE").Point(10, 0, 0, 0);
        file.Add(9, "$EXTMIN").Point(10, 0, 0, 0);
        file.Add(9, "$EXTMAX").Point(10, drawing.Width, drawing.Height, 0);
        file.Add(9, "$LIMMIN").Point(10, 0, 0);
        file.Add(9, "$LIMMAX").Point(10, drawing.Width, drawing.Height);
        file.Add(9, "$LUNITS").Add(70, 2);
        file.Add(9, "$HANDSEED").Add(5, body.NextFreeHandle);
        file.Add(9, "$INSUNITS").Add(70, 4);
        file.Add(9, "$MEASUREMENT").Add(70, 1);
        file.Add(0, "ENDSEC");
        file.Add(0, "SECTION").Add(2, "CLASSES").Add(0, "ENDSEC");
    }

    private void WriteTables()
    {
        body.Add(0, "SECTION").Add(2, "TABLES");
        WriteViewport();
        var types = StartTable("LTYPE", 3);
        foreach (var name in new[] { "ByBlock", "ByLayer", "Continuous" })
            StartRecord("LTYPE", types, "AcDbLinetypeTableRecord", name).Add(3, "").Add(72, 65).Add(73, 0).Add(40, 0.0);
        EndTable();
        WriteLayers();
        var styles = StartTable("STYLE", 1);
        StartRecord("STYLE", styles, "AcDbTextStyleTableRecord", "Standard")
            .Add(40, 0.0).Add(41, 1.0).Add(50, 0.0).Add(71, 0).Add(42, 2.5).Add(3, "txt").Add(4, "");
        EndTable();
        StartTable("VIEW", 0);
        EndTable();
        StartTable("UCS", 0);
        EndTable();
        var applications = StartTable("APPID", 1);
        StartRecord("APPID", applications, "AcDbRegAppTableRecord", "ACAD");
        EndTable();
        WriteDimensionStyle();
        WriteBlockRecords();
        body.Add(0, "ENDSEC");
    }

    private void WriteViewport()
    {
        var table = StartTable("VPORT", 1);
        StartRecord("VPORT", table, "AcDbViewportTableRecord", "*Active")
            .Point(10, 0, 0).Point(11, 1, 1).Point(12, drawing.Width / 2, drawing.Height / 2)
            .Point(13, 0, 0).Point(14, 10, 10).Point(15, 10, 10).Point(16, 0, 0, 1).Point(17, 0, 0, 0)
            .Add(40, Math.Max(drawing.Height, 1)).Add(41, Math.Max(drawing.Width, 1) / Math.Max(drawing.Height, 1))
            .Add(42, 50.0).Add(43, 0.0).Add(44, 0.0).Add(50, 0.0).Add(51, 0.0)
            .Add(71, 0).Add(72, 100).Add(73, 1).Add(74, 3).Add(75, 0).Add(76, 0).Add(77, 0).Add(78, 0);
        EndTable();
    }

    private void WriteLayers()
    {
        var table = StartTable("LAYER", DxfLayer.All.Count + 1);
        foreach (var layer in DxfLayer.All.Prepend(new DxfLayer("0", 7)))
            StartRecord("LAYER", table, "AcDbLayerTableRecord", layer.Name).Add(62, layer.Color).Add(6, "Continuous");
        EndTable();
    }

    /// <summary>The one table whose records carry their handle under group 105.</summary>
    private void WriteDimensionStyle()
    {
        var table = StartTable("DIMSTYLE", 1);
        body.Add(100, "AcDbDimStyleTable").Add(71, 0);
        body.Add(0, "DIMSTYLE").Add(105, body.NewHandle()).Add(330, table)
            .Add(100, "AcDbSymbolTableRecord").Add(100, "AcDbDimStyleTableRecord").Add(2, "Standard").Add(70, 0);
        EndTable();
    }

    private void WriteBlockRecords()
    {
        var table = StartTable("BLOCK_RECORD", 2);
        modelSpace = WriteBlockRecord("*Model_Space");
        paperSpace = WriteBlockRecord("*Paper_Space");
        EndTable();

        string WriteBlockRecord(string name)
        {
            var handle = body.NewHandle();
            body.Add(0, "BLOCK_RECORD").Add(5, handle).Add(330, table)
                .Add(100, "AcDbSymbolTableRecord").Add(100, "AcDbBlockTableRecord").Add(2, name).Add(340, "0");
            return handle;
        }
    }

    private string StartTable(string name, int records)
    {
        var handle = body.NewHandle();
        body.Add(0, "TABLE").Add(2, name).Add(5, handle).Add(330, "0").Add(100, "AcDbSymbolTable").Add(70, records);
        return handle;
    }

    private DxfText StartRecord(string type, string table, string subclass, string name) =>
        body.Add(0, type).Add(5, body.NewHandle()).Add(330, table)
            .Add(100, "AcDbSymbolTableRecord").Add(100, subclass).Add(2, name).Add(70, 0);

    private void EndTable() => body.Add(0, "ENDTAB");

    private void WriteBlocks()
    {
        body.Add(0, "SECTION").Add(2, "BLOCKS");
        WriteBlock("*Model_Space", modelSpace, false);
        WriteBlock("*Paper_Space", paperSpace, true);
        body.Add(0, "ENDSEC");
    }

    private void WriteBlock(string name, string owner, bool paper)
    {
        StartEntity("BLOCK", owner, "0", paper)
            .Add(100, "AcDbBlockBegin").Add(2, name).Add(70, 0).Point(10, 0, 0, 0).Add(3, name).Add(1, "");
        StartEntity("ENDBLK", owner, "0", paper).Add(100, "AcDbBlockEnd");
    }

    private DxfText StartEntity(string type, string owner, string layer, bool paper = false)
    {
        body.Add(0, type).Add(5, body.NewHandle()).Add(330, owner).Add(100, "AcDbEntity");
        return (paper ? body.Add(67, 1) : body).Add(8, layer);
    }

    private void WriteEntities()
    {
        body.Add(0, "SECTION").Add(2, "ENTITIES");
        foreach (var path in drawing.Paths)
            WritePath(path.Shape, DxfLayer.For(path.Use));
        body.Add(0, "ENDSEC");
    }

    private void WritePath(FittedPath path, DxfLayer layer)
    {
        if (path.Circle is { } circle)
        {
            StartEntity("CIRCLE", modelSpace, layer.Name).Add(62, layer.Color)
                .Add(100, "AcDbCircle").Point(10, circle.X, circle.Y, 0).Add(40, circle.Radius);
        }
        else if (path is { Closed: false, Vertices: [{ Bulge: 0 } from, var to] })
        {
            StartEntity("LINE", modelSpace, layer.Name).Add(62, layer.Color)
                .Add(100, "AcDbLine").Point(10, from.X, from.Y, 0).Point(11, to.X, to.Y, 0);
        }
        else if (path.Vertices.Count > 1)
        {
            StartEntity("LWPOLYLINE", modelSpace, layer.Name).Add(62, layer.Color)
                .Add(100, "AcDbPolyline").Add(90, path.Vertices.Count).Add(70, path.Closed ? 1 : 0).Add(43, 0.0);
            foreach (var vertex in path.Vertices)
            {
                body.Point(10, vertex.X, vertex.Y);
                if (vertex.Bulge != 0)
                    body.Add(42, vertex.Bulge);
            }
        }
    }

    private void WriteObjects()
    {
        var (root, groups) = (body.NewHandle(), body.NewHandle());
        body.Add(0, "SECTION").Add(2, "OBJECTS");
        body.Add(0, "DICTIONARY").Add(5, root).Add(330, "0").Add(100, "AcDbDictionary").Add(281, 1)
            .Add(3, "ACAD_GROUP").Add(350, groups);
        body.Add(0, "DICTIONARY").Add(5, groups).Add(330, root).Add(100, "AcDbDictionary").Add(281, 1);
        body.Add(0, "ENDSEC");
    }
}
