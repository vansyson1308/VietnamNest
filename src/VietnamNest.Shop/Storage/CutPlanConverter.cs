using System.Text.Json;
using System.Text.Json.Serialization;
using VietnamNest.Shop.Cutting;

namespace VietnamNest.Shop.Storage;

/// <summary>Writes each part's shape once, however many copies lie on the sheets.</summary>
internal sealed class CutPlanConverter : JsonConverter<CutPlan>
{
    public override CutPlan Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var data = JsonSerializer.Deserialize<PlanData>(ref reader, options)
            ?? throw new JsonException("A cut plan is empty.");
        var sheets = data.Sheets.Select(sheet => new CutSheet(sheet.Number, sheet.Stock,
            sheet.Placed.Select(placed => ToPart(data, placed)).ToList()));
        var unplaced = data.Unplaced
            .Select(left => new UnplacedPart(PartAt(data, left.Part), left.Quantity, left.Reason));
        return new CutPlan(data.MaterialId, sheets.ToList(), unplaced.ToList()) { Color = data.Color };
    }

    public override void Write(Utf8JsonWriter writer, CutPlan value, JsonSerializerOptions options)
    {
        var numbers = new Dictionary<CutPart, int>();
        var sheets = value.Sheets
            .Select(sheet => new SheetData(sheet.Number, sheet.Stock, sheet.Parts.Select(ToNumbers).ToList()))
            .ToList();
        var unplaced = value.Unplaced
            .Select(left => new UnplacedData(NumberOf(left.Part), left.Quantity, left.Reason)).ToList();
        var parts = numbers.OrderBy(pair => pair.Value).Select(pair => pair.Key).ToList();
        var data = new PlanData(value.MaterialId, parts, sheets, unplaced) { Color = value.Color };
        JsonSerializer.Serialize(writer, data, options);

        double[] ToNumbers(PlacedPart placed) => [NumberOf(placed.Part), placed.X, placed.Y, placed.Radians];

        int NumberOf(CutPart part)
        {
            if (!numbers.TryGetValue(part, out var number))
                numbers.Add(part, number = numbers.Count);
            return number;
        }
    }

    private static PlacedPart ToPart(PlanData data, double[] placed) => placed.Length == 4
        ? new PlacedPart(PartAt(data, (int)placed[0]), placed[1], placed[2], placed[3])
        : throw new JsonException("A placed part must have four numbers.");

    private static CutPart PartAt(PlanData data, int number) => number >= 0 && number < data.Parts.Count
        ? data.Parts[number]
        : throw new JsonException("A placed part is not in the plan's list.");

    private sealed record PlanData(string MaterialId, IReadOnlyList<CutPart> Parts, IReadOnlyList<SheetData> Sheets,
        IReadOnlyList<UnplacedData> Unplaced)
    {
        /// <summary>Orders saved before sheets had colors leave it out.</summary>
        public string Color { get; init; } = "";
    }

    /// <summary>Each placed part as its number in the list, X, Y and radians.</summary>
    private sealed record SheetData(int Number, SheetStock Stock, IReadOnlyList<double[]> Placed);

    private sealed record UnplacedData(int Part, int Quantity, string Reason);
}
