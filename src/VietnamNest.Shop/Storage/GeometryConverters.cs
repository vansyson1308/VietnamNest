using System.Text.Json;
using System.Text.Json.Serialization;
using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Storage;

/// <summary>A path as one flat array, x then y, in millimeters to four decimals: what Clipper itself keeps.</summary>
internal sealed class PathConverter : JsonConverter<PathD>
{
    // Far beyond any sheet, and well inside what Clipper can hold.
    private const double LargestMm = 1e8;

    public override PathD Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("A path must be an array of numbers.");
        var path = new PathD();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            var x = ReadNumber(ref reader);
            if (!reader.Read())
                throw new JsonException("A path ends in the middle of a point.");
            path.Add(new PointD(x, ReadNumber(ref reader)));
        }
        return path;
    }

    public override void Write(Utf8JsonWriter writer, PathD value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var point in value)
        {
            writer.WriteNumberValue(Round(point.x));
            writer.WriteNumberValue(Round(point.y));
        }
        writer.WriteEndArray();
    }

    private static double ReadNumber(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out var value)
            || !(Math.Abs(value) <= LargestMm))
            throw new JsonException("A path holds something that is not a length.");
        return value;
    }

    // Adding zero turns -0 into 0.
    private static double Round(double value) => Math.Round(value, Region.Precision) + 0.0;
}

internal sealed class PathsConverter : JsonConverter<PathsD>
{
    private static readonly PathConverter Path = new();

    public override PathsD Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("Paths must be an array.");
        var paths = new PathsD();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            paths.Add(Path.Read(ref reader, typeof(PathD), options));
        return paths;
    }

    public override void Write(Utf8JsonWriter writer, PathsD value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var path in value)
            Path.Write(writer, path, options);
        writer.WriteEndArray();
    }
}

/// <summary>A region as its boundaries. Reading fills them again, so an edited file cannot break the rules.</summary>
internal sealed class RegionConverter : JsonConverter<Region>
{
    private static readonly PathsConverter Paths = new();

    public override Region Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Region.From(Paths.Read(ref reader, typeof(PathsD), options));

    public override void Write(Utf8JsonWriter writer, Region value, JsonSerializerOptions options) =>
        Paths.Write(writer, value.Paths, options);
}
