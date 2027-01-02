using System.Windows.Forms;
using OpenNest.CNC.CuttingStrategy;
using OpenNest.Controls;
using OpenNest.Data;
using OpenNest.Desktop;
using OpenNest.Forms;
using OpenNest.Geometry;
using OpenNest.Localization;
using OpenNest.WinForms.Tests.Forms;

namespace OpenNest.WinForms.Tests.Screens;

/// <summary>
/// Opens the app's windows in Vietnamese and fails on English left in them and on texts that are
/// cut off. The language holds for a whole process, so these run on their own:
/// <c>OPENNEST_LANGUAGE=vi dotnet test ... --filter VietnameseScreenTests</c>. In a run of every
/// test they do nothing.
/// </summary>
public class VietnameseScreenTests
{
    private const string Server = "http://127.0.0.1:1";

    private static readonly Dictionary<string, Func<Form>> Windows = new()
    {
        ["AutoNest"] = () => new AutoNestForm(Job()),
        ["BendLine"] = () => new BendLineDialog(),
        ["BestFit"] = () => new BestFitViewerForm(Job().Drawings, Job().Plates[0], Units.Millimeters),
        ["BomImport"] = () => new BomImportForm(new NestDefaults(), () => new List<MachineConfig>()),
        ["Breakoff"] = () => new BreakoffDialog(),
        ["CadConverter"] = Converter,
        ["Clamps"] = () => new ClampsForm(null, Units.Millimeters, ClampSettings.Fallback, "Laser fiber 1530", _ => { }),
        ["CostEstimate"] = () => new CostEstimateForm(Job()),
        ["CuttingParameters"] = () => new CuttingParametersDialog(),
        ["DimensionCheck"] = () => new DimensionCheckForm(),
        ["EditDrawing"] = () => new EditDrawingForm(),
        ["EditNestInfo"] = NestInfo,
        ["EditPlate"] = () => new EditPlateForm(Job().Plates[0]),
        ["ExportPackage"] = () => new ExportPackageForm(Job(), Array.Empty<MachineConfig>(), Path.GetTempPath()),
        ["ExportPlates"] = () => new ExportPlatesForm(Job(), Path.GetTempPath(), (_, _, _) => { }),
        ["FillPlate"] = () => new FillPlateForm(Job().Drawings),
        ["HoleTable"] = () => new HoleTableForm(),
        ["LedgerCloseout"] = () => new LedgerCloseoutNote("N27-1", 4, Server),
        ["LedgerConflict"] = () => new LedgerCodeConflictForm(Tr.S("Save"), Array.Empty<Data.MaterialLedger.LedgerCodeConflict>()),
        ["NestDefaults"] = () => new NestDefaultsForm(new NestDefaults(), Array.Empty<MachineConfig>(), ("", false)),
        ["NestName"] = () => new NestNameForm("N27-1"),
        ["NestProgress"] = () => new NestProgressForm(new CancellationTokenSource()),
        ["NestValidation"] = () => new NestValidationForm(new[] { "Tấm 1" }, canKeep: true),
        ["Options"] = () => new OptionsForm([]),
        ["PartLabels"] = () => new PartLabelsForm(Job(), new PartLabelSettings()),
        ["PatternTile"] = () => new PatternTileForm(Job()),
        ["PostVerification"] = () => new PostVerificationForm(Job()),
        ["RemnantViewer"] = () => new RemnantViewerForm(),
        ["RotationLimits"] = () => new RotationLimitsForm("A1", 0, System.Math.PI / 2, System.Math.PI / 2, false),
        ["ScaleDrawing"] = () => new ScaleDrawingForm(new Box(0, 0, 10, 6), Dimensions.DimensionCheckResult.None, Units.Millimeters),
        ["Sequence"] = () => new SequenceForm(),
        ["SequenceByPath"] = () => new SequenceByPathForm(),
        ["SetValue"] = () => new SetValueForm(),
        ["ShapeLibrary"] = () => new ShapeLibraryForm(units: Units.Millimeters),
        ["ShopRates"] = () => new ShopRatesForm(new ShopRates(), new[] { "Laser fiber 1530" }, Array.Empty<string>(), ("", false)),
        ["SplitDrawing"] = () => new SplitDrawingForm(Job().Drawings.First()),
        ["StorageMode"] = () => new StorageModeForm(),
        ["SupportGrid"] = () => new SupportGridForm(null, Units.Millimeters, new SupportGridSettings(), "Laser fiber 1530", _ => { }),
        ["SvgScale"] = () => new SvgScaleForm("a.svg", 96, 48, Units.Millimeters),
        ["TabbedCutout"] = () => new TabbedCutoutDialog(),
        ["Timing"] = () => new TimingForm(Job(), null),
    };

    public static TheoryData<string> Names()
    {
        var names = new TheoryData<string>();
        foreach (var name in Windows.Keys)
            names.Add(name);
        return names;
    }

    [Fact]
    public void PartLabels_TakesThePrinterOffsetInMillimeters() => InVietnamese(() =>
    {
        using var form = new PartLabelsForm(Job(), new PartLabelSettings { OffsetX = -0.1, OffsetY = 0.5 });

        Assert.Equal(-2.54m, form.OffsetXBox.Value);
        Assert.Equal(12.7m, form.OffsetYBox.Value);
        form.OffsetXBox.Value = 1.5m;
        Assert.Equal(1.5 / 25.4, form.Settings.OffsetX, 9);
        Assert.Equal(0.5, form.Settings.OffsetY, 9);
    });

    [Fact]
    public void TabDialogs_StartWithATabThatHoldsInTheDrawingsUnits() => StaTestThread.Run(() =>
    {
        using var breakoff = new BreakoffDialog(Units.Millimeters);
        using var cutout = new TabbedCutoutDialog(Units.Millimeters);
        using var inches = new BreakoffDialog();

        Assert.Equal((1.5, 1.5, 0.0625), (breakoff.TabWidth, cutout.TabWidth, inches.TabWidth));
    }, TimeSpan.FromMinutes(1), "The dialogs did not open.");

    [Theory]
    [MemberData(nameof(Names))]
    public void Window_Shows_Whole_Vietnamese_Texts(string name) => InVietnamese(() =>
    {
        using var form = Windows[name]();
        form.Show();
        Application.DoEvents();
        AssertReadable(form, Pages(form));
    });

    [Fact]
    public void MainWindow_Shows_Whole_Vietnamese_Texts()
    {
        if (!IsVietnamese)
            return;
        UndoTestEnv.Run(env =>
        {
            env.Host.Size = new System.Drawing.Size(1366, 768);
            Application.DoEvents();
            AssertReadable(env.Host, Pages(env.Host));
        });
    }

    [Fact]
    public void Thicknesses_AreTheMillimeterSheetsMillsStock()
    {
        if (!IsVietnamese)
            return;
        ScreenWatch.Attach();
        var listed = StandardThicknesses.Entries.Select(entry => StandardThicknesses.Label(entry, Units.Millimeters));
        Assert.Contains("1.2", listed);
        Assert.DoesNotContain(listed, label => label.Contains("ga"));
        Assert.True(StandardThicknesses.TryParse("16 ga", Units.Millimeters, out var gauge));
        Assert.Equal(1.519, gauge, 0.001);
    }

    private static bool IsVietnamese => Environment.GetEnvironmentVariable("OPENNEST_LANGUAGE") == "vi";

    private static void InVietnamese(Action body)
    {
        if (IsVietnamese)
            StaTestThread.Run(body, TimeSpan.FromMinutes(1), "The window did not open.");
    }

    private static void AssertReadable(Form form, IEnumerable<string?> pages)
    {
        var problems = new List<string>();
        foreach (var page in pages)
        {
            Application.DoEvents();
            ScreenWatch.Keep(form, page);
            // The shared test nest is named "undo".
            problems.AddRange(ScreenAudit.Problems(form).Where(problem => !problem.EndsWith("undo")));
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Distinct()));
    }

    /// <summary>Shows each page of each set of tabs in turn, named for its picture.</summary>
    private static IEnumerable<string?> Pages(Form form)
    {
        yield return null;
        foreach (var tabs in ScreenAudit.Self(form).OfType<TabControl>().Where(tabs => tabs.TabCount > 1).ToList())
        {
            for (var page = 1; page < tabs.TabCount; page++)
            {
                tabs.SelectedIndex = page;
                yield return $"{tabs.Name}{page + 1}";
            }
            tabs.SelectedIndex = 0;
        }
        foreach (var list in ScreenAudit.Self(form).OfType<ListBox>().Where(list => list.Name == "navList").ToList())
        {
            for (var page = 1; page < list.Items.Count; page++)
            {
                list.SelectedIndex = page;
                yield return $"page{page + 1}";
            }
        }
    }

    private static Nest Job()
    {
        var nest = new Nest("N27-1") { Units = Units.Millimeters };
        var square = new Drawing("A1", UndoTestEnv.Square(200));
        square.Quantity.Required = 12;
        nest.Drawings.Add(square);
        var plate = nest.CreatePlate();
        plate.Size = new OpenNest.Geometry.Size(1500, 3000);
        plate.Parts.Add(new Part(square, new Vector(20, 20)));
        return nest;
    }

    private static Form NestInfo()
    {
        var form = new EditNestInfoForm();
        form.LoadNestInfo(Job());
        return form;
    }

    private static Form Converter() => new CadConverterForm();
}
