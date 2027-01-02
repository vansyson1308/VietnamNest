using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Cutting;
using VietnamNest.Shop.Tests.Documents;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>
/// Writes down everything that comes out of many orders, for scripts/shop-checks/check_signs.py to measure
/// again from the letters alone. Takes minutes, so it runs only where SHOP_AUDIT names a folder; SHOP_SHARE
/// ("1/3") splits the orders over several computers.
/// </summary>
[Collection(TimedTests.Name)]
public sealed partial class SignAudit
{
    private const int MostStepsOfAdvice = 4;

    private static readonly string? Folder = Environment.GetEnvironmentVariable("SHOP_AUDIT");
    private static readonly string[] RouterFormats = ["gcode-ncstudio", "gcode-richauto", "gcode-mach3"];

    [GeneratedRegex(@"cao từ ([\d.]+) mm")]
    private static partial Regex AdvisedHeight();

    [Fact]
    public async Task Orders_Are_Written_Down_For_The_Checker()
    {
        if (Folder is null)
            return;
        Directory.CreateDirectory(Folder);
        var share = (Environment.GetEnvironmentVariable("SHOP_SHARE") ?? "0/1").Split('/').Select(int.Parse).ToArray();
        using var floor = new ShopFloor();
        var cases = AuditCases.All(floor.Session.Prices).Where((_, i) => i % share[1] == share[0]).ToList();
        foreach (var item in cases)
        {
            object written;
            try
            {
                written = await Run(floor, item);
            }
            catch (Exception failure)
            {
                written = new { name = item.Name, crash = failure.ToString() };
            }
            await using var file = File.Create(Path.Combine(Folder, item.Name + ".json.gz"));
            await using var packed = new GZipStream(file, CompressionLevel.Optimal);
            await JsonSerializer.SerializeAsync(packed, written);
        }
    }

    private static async Task<object> Run(ShopFloor floor, AuditCase item)
    {
        var session = floor.Session;
        var clock = Stopwatch.StartNew();
        var specs = item.Signs.Select(spec =>
            AuditCases.WithPanel(spec, session.DraftSign(spec with { Panel = null }, new Customer()).Build.Artwork))
            .ToList();
        var drafts = specs.Select(spec => session.DraftSign(spec, new Customer())).ToList();
        var drafting = clock.ElapsedMilliseconds;
        clock.Restart();
        var options = new LayoutOptions { TimePerMaterial = TimeSpan.FromSeconds(3) };
        var layout = await session.LayOutAsync(specs, null, new Customer(), options, null, default);
        var nesting = clock.ElapsedMilliseconds;
        var quote = session.QuoteFor(layout, specs.Select(_ => (SellingPrice?)null).ToList(),
            [QuoteBuilder.Extra("Công lắp đặt", 900_000, 400_000)]);
        var order = DocumentSamples.Order() with
        {
            Signs = specs,
            Quote = quote,
            CutPlans = layout.Plans,
            UsesSamplePrices = true,
        };
        return new
        {
            name = item.Name,
            draftingMs = drafting,
            nestingMs = nesting,
            signs = layout.Signs.Zip(drafts, (sign, draft) => Describe(session, sign, draft)),
            plans = layout.Plans.Select(plan => Describe(plan, session.Prices)),
            offcuts = layout.Offcuts.Select(piece => new
            {
                material = piece.MaterialId,
                sheet = piece.SheetNumber,
                rings = Rings(piece.OnSheet),
                value = piece.ValueVnd,
            }),
            notices = layout.Notices.Select(Describe),
            quote = new
            {
                lines = quote.Lines.Select(line => new
                {
                    line.Description,
                    line.Unit,
                    line.Quantity,
                    line.UnitPriceVnd,
                    line.AmountVnd,
                    line.CostVnd,
                }),
                quote.SubtotalVnd,
                quote.DiscountPercent,
                quote.DiscountVnd,
                quote.VatPercent,
                quote.VatVnd,
                quote.TotalVnd,
            },
            papers = Papers(floor, order, layout),
            files = ExportFaults(floor, layout),
        };
    }

    private static object Describe(ShopSession session, SignDraft sign, SignDraft draft)
    {
        var (build, spec, prices) = (sign.Build, sign.Spec, session.Prices);
        var sides = prices.Returns.FirstOrDefault(item => item.Id == spec.Construction.ReturnMaterialId);
        var module = prices.LedModules.FirstOrDefault(item => item.Id == build.Leds?.ModuleId);
        return new
        {
            kind = spec.Construction.Id,
            copies = spec.Quantity,
            color = spec.FaceColor,
            lighting = spec.Construction.Lighting.ToString(),
            isPanel = spec.Construction.IsPanel,
            least = spec.Construction.MinimumStrokeMm,
            panel = spec.Panel is { } panel ? new[] { panel.WidthMm, panel.HeightMm } : null,
            frame = Frame(spec, build.Artwork),
            layers = spec.Construction.Layers.Select(layer => new
            {
                role = layer.Role.ToString(),
                material = layer.MaterialId,
                offset = layer.OffsetMm,
                rim = layer.RimWidthMm,
                mirrored = layer.Mirrored,
            }),
            lines = spec.Lines.Select(line => new { line.Text, line.CapHeightMm, font = line.Font!.FilePath }),
            sides = sides is null ? null : new
            {
                sides.ThicknessMm,
                sheet = sides.SheetMaterialId,
                heights = sides.Heights.Select(h => h.HeightMm),
            },
            depth = build.ReturnDepthMm,
            glyphs = build.Artwork.Glyphs.Select(glyph => new
            {
                glyph.Text,
                glyph.Line,
                glyph.HeightMm,
                rings = Rings(glyph.Shape),
            }),
            parts = build.Parts.Select(part => new
            {
                part.Id,
                part.Name,
                part.MaterialId,
                part.Color,
                part.Quantity,
                rings = Rings(part.Shape),
                marks = part.Marks.Select(mark => new { mark.Closed, points = mark.Points.Select(Pair) }),
            }),
            returns = build.Returns.Select(strip => new
            {
                strip.Name,
                strip.Glyph,
                strip.LengthMm,
                strip.HeightMm,
                strip.JoinMm,
                bends = strip.Bends.Select(bend => new[] { bend.AtMm, bend.Degrees }),
            }),
            leds = build.Leds is not { } leds || module is null ? null : new
            {
                leds.PitchMm,
                module.LengthMm,
                module.WidthMm,
                moduleWatts = module.Watts,
                module.MaxPerRun,
                leds.Watts,
                leds.DesignWatts,
                leds.RunCount,
                positions = leds.Positions.Select(at => new[] { at.X, at.Y, at.Radians, at.Glyph, at.Run }),
                supplies = leds.PowerSupplies.Select(pick => new { id = pick.PowerSupplyId, count = pick.Count }),
                stock = prices.PowerSupplies.Select(supply => new { supply.Id, supply.UsableWatts, supply.PriceVnd }),
            },
            letters = build.Letters.Select(letter => new
            {
                letter.Glyph,
                letter.NarrowestStrokeMm,
                letter.SmallestHeightMm,
                letter.PieceCount,
            }),
            notices = build.Notices.Select(Describe),
            shown = sign.Notices.Select(Describe),
            cost = sign.Estimate.Cost.Lines.Select(line => new
            {
                group = line.Group.ToString(),
                line.Name,
                line.Unit,
                line.Quantity,
                line.UnitCostVnd,
                line.AmountVnd,
            }),
            costTotal = sign.Estimate.Cost.TotalVnd,
            overhead = sign.Estimate.Cost.OverheadPercent,
            draftTotal = draft.Estimate.Cost.TotalVnd,
            prices = sign.Estimate.Prices.Select(price => new
            {
                method = price.Method.ToString(),
                price.UnitVnd,
                price.Copies,
                price.CostVnd,
                price.Explanation,
            }),
            advice = FollowAdvice(session, draft),
        };
    }

    private static double[]? Frame(SignSpec spec, SignArtwork artwork)
    {
        if (!spec.Construction.IsPanel || artwork.Glyphs.Count == 0)
            return null;
        var panel = BackgroundPanel.SizeOf(spec, artwork);
        return [panel.WidthMm, panel.HeightMm];
    }

    /// <summary>Does what the notices say about height, as a shop would, and notes what is left to say.</summary>
    private static List<object> FollowAdvice(ShopSession session, SignDraft draft)
    {
        var steps = new List<object>();
        for (var step = 0; step < MostStepsOfAdvice; step++)
        {
            if (draft.Spec.Artwork is { } drawing)
            {
                var whole = draft.Build.Notices.Select(notice => AdvisedHeight().Match(notice.Text))
                    .Where(found => found.Success)
                    .Select(found => double.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
                if (whole.Count == 0)
                    break;
                var larger = drawing with { HeightMm = Math.Max(whole.Max(), drawing.HeightMm) };
                draft = session.DraftSign(draft.Spec with { Artwork = larger, Panel = null }, new Customer());
                steps.Add(new
                {
                    heights = new[] { larger.HeightMm },
                    left = draft.Build.Notices.Select(Describe),
                });
                continue;
            }
            var wanted = draft.Build.Notices
                .Select(notice => (Notice: notice, Height: AdvisedHeight().Match(notice.Text)))
                .Where(found => found.Height.Success && found.Notice.Glyphs.Count > 0)
                .SelectMany(found => found.Notice.Glyphs.Select(glyph => (draft.Build.Artwork.Glyphs[glyph].Line,
                    Height: double.Parse(found.Height.Groups[1].Value, CultureInfo.InvariantCulture))))
                .GroupBy(found => found.Line).ToDictionary(line => line.Key, line => line.Max(found => found.Height));
            if (wanted.Count == 0)
                break;
            var lines = draft.Spec.Lines.Select((line, i) => wanted.TryGetValue(i, out var height)
                ? line with { CapHeightMm = Math.Max(height, line.CapHeightMm) }
                : line).ToList();
            draft = session.DraftSign(draft.Spec with { Lines = lines, Panel = null }, new Customer());
            steps.Add(new
            {
                heights = lines.Select(line => line.CapHeightMm).ToArray(),
                left = draft.Build.Notices.Select(Describe),
            });
        }
        return steps;
    }

    private static object Papers(ShopFloor floor, Order order, JobLayout layout)
    {
        var folder = Directory.CreateDirectory(Path.Combine(floor.CutFolder, "giay")).FullName;
        var builds = layout.Signs.Select(sign => sign.Build).ToList();
        string Of(string name, Action<string> write)
        {
            var path = Path.Combine(folder, name + ".pdf");
            write(path);
            return string.Join("\n", PdfProbe.Open(path).Select(page => page.AllText));
        }
        return new
        {
            quote = Of("bao-gia", path => ShopDocuments.WriteQuote(order, DocumentSamples.Workshop, builds, path)),
            ticket = Of("phieu", path => ShopDocuments.WriteProductionTicket(order, DocumentSamples.Workshop, builds,
                layout.Plans, floor.Session.Prices, path)),
            sheets = Of("cat", path => ShopDocuments.WriteCuttingSheets(order, layout.Plans, floor.Session.Prices,
                path)),
        };
    }

    /// <summary>Exports as the app does, then routed sheets as G-code too, and reads everything back.</summary>
    private static List<string> ExportFaults(ShopFloor floor, JobLayout layout)
    {
        var faults = new List<string>();
        var (session, number) = (floor.Session, 0);
        Try(() => OrderChecks.ExportsRight(session, layout));
        foreach (var plan in layout.Plans.Where(plan => plan.Sheets.Count > 0))
        {
            if (session.Prices.Material(plan.MaterialId) is not
                { Family: MaterialFamily.Formex or MaterialFamily.AluComposite })
                continue;
            var router = session.StartingRouter(plan.MaterialId, RouterZero.SheetTop) with { TabsPerPart = 2 };
            var format = MachineFormat.Find(RouterFormats[number++ % RouterFormats.Length])!;
            Try(() => Routes(plan.Sheets, format, router));
        }
        return faults;

        void Try(Action check)
        {
            try
            {
                check();
            }
            catch (Exception fault)
            {
                faults.Add(fault.Message);
            }
        }
    }

    private static void Routes(IReadOnlyList<CutSheet> sheets, MachineFormat format,
        RouterSettings router)
    {
        using var checker = new FileChecker();
        var result = CutExporter.ExportSheets(sheets, format, new ExportSettings { Router = router }, checker.Folder);
        Assert.True(result.Succeeded, string.Join("\n", result.Notices.Select(notice => notice.Text)));
        foreach (var (file, sheet) in result.Files.Zip(sheets))
            checker.Add(file, format, sheet, 5, router);
        checker.AssertPasses();
    }

    private static object Describe(CutPlan plan, PriceBook prices)
    {
        var material = prices.Material(plan.MaterialId)!;
        return new
        {
            material = plan.MaterialId,
            color = plan.Color,
            family = material.Family.ToString(),
            material.ThicknessMm,
            turns = material.PartsMayTurn,
            sheets = plan.Sheets.Select(sheet => new
            {
                sheet.Number,
                sheet.Stock.LengthMm,
                sheet.Stock.WidthMm,
                sheet.Stock.PriceVnd,
                sheet.Stock.Name,
                parts = sheet.Parts.Select(part => new
                {
                    id = part.Part.Id,
                    at = new[] { part.X, part.Y, part.Radians },
                }),
            }),
            unplaced = plan.Unplaced.Select(left => new { left.Part.Id, left.Quantity, left.Reason }),
        };
    }

    private static object Describe(Notice notice) =>
        new { level = notice.Level.ToString(), notice.Text, notice.Glyphs };

    private static IEnumerable<IEnumerable<double[]>> Rings(Region shape) =>
        shape.Paths.Select(path => path.Select(Pair));

    private static double[] Pair(PointD point) => [Math.Round(point.x, 4), Math.Round(point.y, 4)];
}
