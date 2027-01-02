using OpenNest.Data;
using OpenNest.Desktop;
using OpenNest.Forms;
using OpenNest.Translated;

namespace OpenNest.WinForms.Tests.Screens;

/// <summary>The settings a PC that never ran the app gets in Vietnam.</summary>
public sealed class FirstStartTests : IDisposable
{
    private readonly string settings = Directory.CreateTempSubdirectory("vietnamnest-first-").FullName;

    public void Dispose() => Directory.Delete(settings, recursive: true);

    [Fact]
    public void Prepare_StartsNestsInMillimetersOnTheSampleLaser()
    {
        FirstStart.Prepare(settings, MachineConfigForm.MachineLibraryDirectory);

        var defaults = NestDefaults.Load(Path.Combine(settings, "defaults.json"), out var status);
        var machine = Assert.Single(LocalJsonProvider.ReadMachines(Path.Combine(settings, "Machines")));
        var nest = NewNestSource.CreateDefaultNest(defaults, new[] { machine });
        Assert.Equal(NestDefaultsStatus.Ok, status);
        Assert.Equal(Units.Millimeters, nest.Units);
        Assert.Equal((1500.0, 3000.0), (nest.PlateDefaults.Size.Width, nest.PlateDefaults.Size.Length));
        Assert.Equal("Laser fiber 1530", nest.Machine.Name);
        Assert.Equal(300, nest.MinimumRemnantDimension);
        var rates = ShopRates.Load(Path.Combine(settings, "shop-rates.json"), out _);
        Assert.Equal(WeightUnit.Kilograms, rates.WeightUnit);
        Assert.Equal(300, rates.RemnantCredit.MinimumDimension * 25.4, 6);
    }

    [Fact]
    public void Prepare_LeavesPostsForMachinesNoShopHereHasOffTheMenus()
    {
        FirstStart.Prepare(settings, MachineConfigForm.MachineLibraryDirectory);

        var stored = UserSettingsFile.Read(Path.Combine(settings, "user-settings.json"));
        var hidden = PostProcessorVisibility.ParseHidden(stored["HiddenPostProcessors"]);
        var loaded = PostProcessorLoader.Load(PostProcessorLoader.DefaultDirectory).PostProcessors;
        Assert.Equal(4, hidden.Count);
        Assert.Contains("Cincinnati CL-707", hidden);
        // Empty where the tests run without the posts beside them.
        Assert.Empty(PostProcessorVisibility.Shown(loaded, hidden).Select(post => post.Name));
    }

    [Fact]
    public void SampleLaser_GivesSheetsSpacingAndWeightInMetricUnits()
    {
        FirstStart.Prepare(settings, MachineConfigForm.MachineLibraryDirectory);
        var machine = LocalJsonProvider.ReadMachines(Path.Combine(settings, "Machines")).Single();

        var sheets = MachineCuttingDefaults.PlateOptionsFor(machine, "Inox", "304", 1.5, Units.Millimeters);

        Assert.Contains(sheets, sheet => sheet is { Width: 1220, Length: 2440 });
        Assert.Contains(sheets, sheet => sheet is { Width: 1500, Length: 3000 });
        // A 1 x 1219 x 2438 mm sheet of 304 weighs 23.6 kg in the mills' own tables.
        var pounds = 1.219 * 2.438 * 0.001 * 61023.744 * machine.GetMaterial("Inox", "304")!.Density;
        Assert.Equal(23.6, pounds * 0.45359237, 0.1);
    }

    [Fact]
    public void Prepare_KeepsWhatThePcHas()
    {
        var machines = Directory.CreateDirectory(Path.Combine(settings, "Machines")).FullName;
        new LocalJsonProvider(machines).SaveMachine(new MachineConfig { Name = "CO2 1390" });
        new NestDefaults { PartSpacing = 7 }.Save(Path.Combine(settings, "defaults.json"));

        FirstStart.Prepare(settings, MachineConfigForm.MachineLibraryDirectory);

        Assert.Equal("CO2 1390", Assert.Single(LocalJsonProvider.ReadMachines(machines)).Name);
        Assert.Equal(7, NestDefaults.Load(Path.Combine(settings, "defaults.json")).PartSpacing);
    }
}
