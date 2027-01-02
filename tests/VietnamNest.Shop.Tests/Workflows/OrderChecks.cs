using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Cutting;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>What must hold for every order, whatever the sign.</summary>
internal static class OrderChecks
{
    private const int MostNoticeLines = 6;

    /// <summary>Every piece of every sign is on a sheet as often as it is needed.</summary>
    public static void HoldsEveryPiece(JobLayout layout)
    {
        Assert.All(layout.Plans, plan => Assert.True(plan.IsComplete, string.Join("\n",
            plan.Unplaced.Select(left => $"{left.Part.Id} {left.Part.Name} x{left.Quantity}: {left.Reason}"))));
        var placed = layout.Plans.SelectMany(plan => plan.Sheets).SelectMany(sheet => sheet.Parts)
            .GroupBy(part => part.Part.Id).Select(group => (Id: group.Key, Count: group.Count()))
            .OrderBy(part => part.Id, StringComparer.Ordinal);
        var wanted = layout.Signs.SelectMany(sign => sign.Build.Parts.Select(part =>
            (part.Id, Count: part.Quantity * sign.Spec.Quantity))).OrderBy(part => part.Id, StringComparer.Ordinal);
        Assert.Equal(wanted.ToList(), placed.ToList());
    }

    public static void ReadsWell(IReadOnlyList<Notice> notices)
    {
        Assert.InRange(notices.Count, 0, MostNoticeLines);
        Assert.Equal(notices.OrderByDescending(notice => notice.Level), notices);
        Assert.All(notices, notice =>
        {
            Assert.InRange(notice.Text.Length, 20, 260);
            Assert.EndsWith(".", notice.Text);
            // Material ids such as "mica-sua-3" mean nothing to the shop.
            Assert.DoesNotMatch("[a-z]-[a-z0-9]", notice.Text);
        });
    }

    public static void IsLitAndPriced(SignDraft sign)
    {
        Assert.True(sign.Estimate.Cost.IsComplete, string.Join("\n", sign.Estimate.Cost.Notices));
        Assert.All(sign.Estimate.Prices, price => Assert.True(price.UnitVnd > 0));
        if (sign.Spec.Construction.Lighting == Lighting.None)
            return;
        Assert.NotEmpty(sign.Build.Leds!.Positions);
        Assert.NotEmpty(sign.Build.Leds.PowerSupplies);
    }

    /// <summary>Exports everything and has the Python reader compare the files with the sheets.</summary>
    public static IReadOnlyList<MachineChoice> ExportsRight(ShopSession session, JobLayout layout)
    {
        using var checker = new FileChecker();
        var machines = session.DefaultMachines(layout, "BG-2701-003");
        var result = session.ExportCutting(layout, machines, checker.Folder, false);
        Assert.True(result.Succeeded, string.Join("\n", result.Notices.Select(notice => notice.Text)));
        var sheets = layout.Plans.SelectMany(plan => plan.Sheets
            .Select(sheet => (Sheet: sheet, Machine: machines.Single(machine =>
                machine.MaterialId == plan.MaterialId && machine.Color == plan.Color)))).ToList();
        Assert.Equal(sheets.Count, result.Files.Count);
        Assert.Equal(result.Files.Count, result.Files.Select(file => file.Path).Distinct().Count());
        foreach (var (file, (sheet, machine)) in result.Files.Zip(sheets))
            checker.Add(file, MachineFormat.Find(machine.FormatId)!, sheet, gap: 2);
        checker.AssertPasses();
        return machines;
    }
}
