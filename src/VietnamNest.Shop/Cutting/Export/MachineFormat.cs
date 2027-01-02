using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>One kind of file for one kind of machine.</summary>
public abstract class MachineFormat
{
    /// <summary>Saved in settings; never changes.</summary>
    public abstract string Id { get; }

    public abstract string Name { get; }

    /// <summary>Which machines and software it is for.</summary>
    public abstract string Description { get; }

    /// <summary>With the dot, for example ".dxf".</summary>
    public abstract string Extension { get; }

    /// <summary>Stays false until a shop has cut a piece from such a file.</summary>
    public virtual bool FieldTested => false;

    /// <summary>True when <see cref="ExportSettings.Router"/> must be filled in.</summary>
    public virtual bool NeedsRouterSettings => false;

    /// <summary>What the worker does in the machine's software to open the file correctly.</summary>
    public abstract string Instructions { get; }

    /// <summary>Every format, the usual choice for each machine first.</summary>
    public static IReadOnlyList<MachineFormat> All { get; } =
    [
        new AcrylicLaserDxf(),
        new MetalLaserDxf(),
        new LightBurnSvg(),
        new NcStudioGcode(),
        new RichAutoGcode(),
        new Mach3Gcode(),
        new OldPolylineDxf(),
        new OldLineDxf(),
    ];

    public static MachineFormat? Find(string id) => All.FirstOrDefault(format => format.Id == id);

    /// <summary>
    /// The same file with a note no machine acts on. Formats where old controllers may trip over one return the
    /// text as it is; the note in the folder speaks for them.
    /// </summary>
    internal virtual string WithNote(string text, string note) => text;

    internal abstract IReadOnlyList<RenderedFile> Render(CutPage page, ExportSettings settings);
}

/// <summary>A file's text before it is written. Suffix goes after the page's name.</summary>
internal sealed record RenderedFile(string Suffix, string Text, IReadOnlyList<Notice> Notices);
