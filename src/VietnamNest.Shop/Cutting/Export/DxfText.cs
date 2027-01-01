using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>A DXF layer with its AutoCAD color number.</summary>
internal sealed record DxfLayer(string Name, int Color)
{
    public static readonly DxfLayer Cut = new("CAT", 1);
    public static readonly DxfLayer Engrave = new("KHAC", 5);
    public static readonly DxfLayer Helper = new("PHU", 3);
    public static readonly IReadOnlyList<DxfLayer> All = [Cut, Engrave, Helper];

    public static DxfLayer For(PathUse use) => use switch
    {
        PathUse.Cut => Cut,
        PathUse.Engrave => Engrave,
        _ => Helper,
    };
}

/// <summary>Group codes and values, one pair after another, with handles given out in order.</summary>
internal sealed class DxfText
{
    private readonly StringBuilder text = new();
    private int lastHandle;

    /// <summary>A handle no object in the file uses.</summary>
    public string NextFreeHandle => (lastHandle + 1).ToString("X", CultureInfo.InvariantCulture);

    public string NewHandle() => (++lastHandle).ToString("X", CultureInfo.InvariantCulture);

    public DxfText Add(int code, string value)
    {
        text.Append(code.ToString(CultureInfo.InvariantCulture).PadLeft(3)).Append("\r\n").Append(value).Append("\r\n");
        return this;
    }

    public DxfText Add(int code, int value) => Add(code, value.ToString(CultureInfo.InvariantCulture));

    public DxfText Add(int code, double value) => Add(code, Number(value));

    public DxfText Point(int code, double x, double y, double? z = null)
    {
        Add(code, x).Add(code + 10, y);
        return z is { } height ? Add(code + 20, height) : this;
    }

    public void Append(DxfText other) => text.Append(other.text);

    public override string ToString() => text.ToString();

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 8);
        return (rounded == 0 ? 0 : rounded).ToString("0.0#######", CultureInfo.InvariantCulture);
    }
}
