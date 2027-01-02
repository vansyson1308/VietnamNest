using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Workflows;

/// <summary>The machine and settings each material was last sent to, newest first.</summary>
internal sealed record MachineBook
{
    public int Version { get; init; } = 1;
    public IReadOnlyList<MachineRecord> Recent { get; init; } = [];
}

/// <summary>One remembered choice. The family lets another thickness of the same material follow it.</summary>
internal sealed record MachineRecord(MaterialFamily Family, double ThicknessMm, MachineChoice Choice);

/// <summary>Remembers which machine cuts what, so the shop chooses once.</summary>
internal sealed class MachineMemory(ShopFolder folder)
{
    private const int NewestVersion = 1;
    private const int MostRemembered = 200;
    private const string AcrylicLaser = "dxf-laser-mica";
    private const string MetalLaser = "dxf-laser-kim-loai";

    // Routers read G-code only after the shop has said where Z0 is, so the first choice is a drawing.
    private const string RouterDrawing = "dxf-r12";

    private readonly JsonStore<MachineBook> store =
        new(folder, folder.MachineFile, () => new MachineBook(), book => book.Version, NewestVersion);

    public MachineChoice ChoiceFor(SheetMaterial material)
    {
        if (Find(material) is not { } last)
            return new MachineChoice(material.Id, UsualFormat(material.Family), new ExportSettings());
        var router = last.Choice.Settings.Router;
        return last.Choice with
        {
            MaterialId = material.Id,
            Color = "",
            Settings = last.Choice.Settings with
            {
                Overwrite = false,
                Router = router is null ? null : router with { ThicknessMm = material.ThicknessMm },
            },
        };
    }

    public string FormatFor(MaterialFamily family) =>
        store.Load().Value.Recent.FirstOrDefault(record => record.Family == family)?.Choice.FormatId
        ?? UsualFormat(family);

    /// <summary>Forgets what each thickness of the family was sent to, so all of them follow the new choice.</summary>
    public void SetFormat(MaterialFamily family, string formatId) => store.Change(book =>
    {
        var others = book.Recent.Where(record => record.Family != family);
        var known = book.Recent.FirstOrDefault(record => record.Family == family
            && record.Choice.FormatId == formatId);
        // The id of no material: every thickness finds it through its family.
        var record = known ?? new MachineRecord(family, 0, new MachineChoice($"{family}", formatId, new ExportSettings()));
        return (book with { Recent = [record, .. others] }, true);
    });

    /// <summary>The bit that cuts a material, or null when a laser does.</summary>
    public double? RouterBitFor(SheetMaterial material)
    {
        if (Find(material) is not { } last)
            return IsRouted(material.Family) ? RouterStarts.UsualBitMm : null;
        if (MachineFormat.Find(last.Choice.FormatId) is { NeedsRouterSettings: true })
            return last.Choice.Settings.Router?.ToolDiameterMm ?? RouterStarts.UsualBitMm;
        return last.Choice.FormatId is AcrylicLaser or MetalLaser || !IsRouted(material.Family)
            ? null
            : RouterStarts.UsualBitMm;
    }

    public void Remember(IEnumerable<(SheetMaterial Material, MachineChoice Choice)> choices)
    {
        var used = choices.Select(item => new MachineRecord(item.Material.Family, item.Material.ThicknessMm,
            item.Choice with { Settings = item.Choice.Settings with { Overwrite = false, FileCode = "" } })).ToList();
        try
        {
            store.Change(book => (book with { Recent = Newest(used, book.Recent) }, true));
        }
        catch (ShopDataException)
        {
            // The files are already written; not remembering only means choosing again next time.
        }
    }

    private static List<MachineRecord> Newest(List<MachineRecord> used, IReadOnlyList<MachineRecord> before) =>
        used.Concat(before).DistinctBy(record => record.Choice.MaterialId).Take(MostRemembered).ToList();

    private MachineRecord? Find(SheetMaterial material)
    {
        var recent = store.Load().Value.Recent;
        return recent.FirstOrDefault(record => record.Choice.MaterialId == material.Id)
            ?? recent.FirstOrDefault(record => record.Family == material.Family);
    }

    private static string UsualFormat(MaterialFamily family) => family switch
    {
        MaterialFamily.Acrylic or MaterialFamily.AcrylicMirror or MaterialFamily.Wood => AcrylicLaser,
        _ when IsRouted(family) => RouterDrawing,
        MaterialFamily.Other => AcrylicLaser,
        _ => MetalLaser,
    };

    // A laser burns formex to a poisonous gas and does not get through the aluminum of alu.
    private static bool IsRouted(MaterialFamily family) =>
        family is MaterialFamily.Formex or MaterialFamily.AluComposite;
}
