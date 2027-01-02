using System.Diagnostics;
using System.Text;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Workflows;

public class Probe
{
    [Fact]
    public void Times()
    {
        using var floor = new ShopFloor();
        var build = floor.Session.DraftSign(ShopFloor.Sign("alu-khoet", ("NHÀ THUỐC ĐỨC TÍN", 200)), new Customer()).Build;
        var log = new StringBuilder();
        foreach (var part in build.Parts)
            log.Append($"{part.Id} {part.Shape.Width:0.0}x{part.Shape.Height:0.0} paths {part.Shape.Paths.Count} points {part.Shape.Paths.Sum(p => p.Count)}\n");
        var alu = build.Parts.Where(part => part.MaterialId == "alu-3").ToList();
        var mica = build.Parts.Where(part => part.MaterialId != "alu-3").ToList();
        var big = alu.Where(part => part.Shape.Width > 300).ToList();
        SheetStock small = new() { Id = "a", Name = "a", MaterialId = "alu-3", LengthMm = 2440, WidthMm = 1220, PriceVnd = 950_000 };
        var large = small with { Id = "b", LengthMm = 3000, WidthMm = 1500, PriceVnd = 1_436_000 };
        var settings = NestSettings.ForRouter(3.175) with { TimeLimit = TimeSpan.FromSeconds(4), SettleTime = TimeSpan.FromSeconds(4) };
        Time("mica", mica.Select(part => part with { MaterialId = "alu-3" }), [small], settings);
        Time("alu", alu, [small, large], settings);
        Time("alu quarter", alu, [small, large], settings with { Turning = PartTurning.QuarterTurns });
        Time("alu filled", alu.Select(Filled), [small, large], settings);
        Time("alu filled quarter", alu.Select(Filled), [small, large], settings with { Turning = PartTurning.QuarterTurns });
        Time("panels only", big, [small, large], settings);
        Time("panels only filled", big.Select(Filled), [small, large], settings);
        Time("large only", alu, [large], settings);
        Time("limit 10", alu, [small, large], settings with { TimeLimit = TimeSpan.FromSeconds(10) });
        Assert.Fail(log.ToString());

        void Time(string name, IEnumerable<CutPart> parts, SheetStock[] stock, NestSettings with)
        {
            var notes = new List<string>();
            var clock = Stopwatch.StartNew();
            var plan = SheetNester.Plan(parts.ToList(), stock, with, new Notes(note => notes.Add($"{note.Elapsed.TotalSeconds:0.0}s/{note.SheetCount}"))).Single();
            log.Append($"{name}: {clock.Elapsed.TotalSeconds:0.0} s, {plan.Sheets.Count} sheets, left {plan.Unplaced.Count}; {string.Join(" ", notes)}\n");
        }
    }

    private static CutPart Filled(CutPart part) => part with
    {
        Shape = Region.From(new PathsD(part.Shape.Paths.Where(path => Clipper.Area(path) > 0))),
    };

    private sealed class Notes(Action<NestProgressNote> add) : IProgress<NestProgressNote>
    {
        public void Report(NestProgressNote value) => add(value);
    }
}
