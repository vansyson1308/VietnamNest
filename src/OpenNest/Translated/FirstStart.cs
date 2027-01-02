using System;
using System.Diagnostics;
using System.IO;
using OpenNest.Data;
using OpenNest.Forms;
using OpenNest.Geometry;

namespace OpenNest.Translated
{
    /// <summary>
    /// What a PC that never ran the app starts with in Vietnam: nests in millimeters on a
    /// 1500 x 3000 sheet, one sample fiber laser with the materials shops there stock, and weights
    /// in kilograms. Files the PC already has are left alone.
    /// </summary>
    internal static class FirstStart
    {
        // machines/vietnam/laser-fiber-1530.json
        private static readonly Guid SampleMachine = new("5d1c6a10-1530-4b3e-9a51-0f1530fbe001");

        internal static void Prepare() => Prepare(AppDataDirectory.Path, MachineConfigForm.MachineLibraryDirectory);

        internal static void Prepare(string settings, string machineLibrary)
        {
            try
            {
                var machine = AddSampleMachine(Path.Combine(settings, "Machines"), machineLibrary);
                AddNestDefaults(Path.Combine(settings, Path.GetFileName(NestDefaults.DefaultPath)), machine);
                AddShopRates(Path.Combine(settings, Path.GetFileName(ShopRates.DefaultPath)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The app then starts with its own built-in values, in inches.
                Trace.TraceWarning($"First-start settings were not written: {ex.Message}");
            }
        }

        private static Guid? AddSampleMachine(string machines, string library)
        {
            var sample = LocalJsonProvider.ReadMachines(library).Find(machine => machine.Id == SampleMachine);
            if (sample == null || LocalJsonProvider.ReadMachines(machines).Count > 0)
                return null;
            new LocalJsonProvider(machines).SaveMachine(sample);
            return sample.Id;
        }

        private static void AddNestDefaults(string path, Guid? machine)
        {
            if (File.Exists(path))
                return;
            new NestDefaults
            {
                Units = Units.Millimeters,
                Size = new Size(1500, 3000),
                PartSpacing = 3,
                EdgeSpacing = new Spacing(10, 10, 10, 10),
                MachineId = machine,
            }.Save(path);
        }

        private static void AddShopRates(string path)
        {
            if (!File.Exists(path))
                new ShopRates
                {
                    WeightUnit = WeightUnit.Kilograms,
                    RemnantCredit = { MinimumDimension = 300 / 25.4 },
                }.Save(path);
        }
    }
}
