using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace OpenNest.Localization;

/// <summary>
/// Looks shown texts up in the chosen language. The build writes the calls: it turns each
/// translated text of the source into <see cref="S(string, string?)"/> or
/// <see cref="F(string, object?[], string?)"/>, so the source itself stays English.
/// Until <see cref="Use"/> names a language every text comes back unchanged, which is what
/// servers, command lines and tests want.
/// </summary>
public static class Tr
{
    private const char ContextSeparator = '\u0004';
    private const string ValuesContext = "values";

    /// <summary>What the source calls the app.</summary>
    private const string SourceName = "OpenNest";

    /// <summary>In shown texts, the name of a setting another program reads, which stays as it is.</summary>
    private const string KeyPrefix = "Keys:";

    private static Dictionary<string, string>? _texts;
    private static string _productName = SourceName;

    /// <summary>The language in use: "vi", or "en" for the source's own texts.</summary>
    public static string Language { get; private set; } = "en";

    /// <summary>Chooses the language. Call it before any window or static text is created.</summary>
    public static void Use(string language)
    {
        _texts = language == "vi" ? Load("vi/") : null;
        Language = _texts == null ? "en" : language;
    }

    /// <summary>
    /// Shows <paramref name="name"/> wherever a text, in either language, calls the app OpenNest.
    /// Call it with <see cref="Use"/>, before any window.
    /// </summary>
    public static void NameProduct(string name) => _productName = name;

    /// <summary>A text without values.</summary>
    /// <param name="context">The source file whose own wording is wanted, when it has one.</param>
    public static string S(string text, string? context = null)
    {
        var texts = _texts;
        return WithProductName(texts == null ? text : Find(texts, text, context) ?? text);
    }

    /// <summary>A text with values, in the composite format <see cref="string.Format(string, object?[])"/> takes.</summary>
    public static string F(string format, object?[] args, string? context = null) =>
        F(CultureInfo.CurrentCulture, format, args, context);

    /// <summary>A text with values written the way <paramref name="provider"/> writes them.</summary>
    public static string F(IFormatProvider? provider, string format, object?[] args, string? context = null)
    {
        if (_texts != null)
        {
            for (var i = 0; i < args.Length; i++)
                args[i] = args[i] is Enum value ? Value(value) : args[i];
        }
        return string.Format(provider, S(format, context), args);
    }

    /// <summary>
    /// A choice as the operator reads it: an enum value, or a name the code stores and compares in
    /// English. The catalog lists them under "values", by their name or as Type.Name.
    /// </summary>
    public static string Value(object? value)
    {
        var name = value?.ToString() ?? "";
        if (_texts == null || name.Length == 0)
            return name;
        if (value is Enum && Find(_texts, $"{value.GetType().Name}.{name}", ValuesContext) is { } own)
            return own;
        return Find(_texts, name, ValuesContext) ?? name;
    }

    private static string WithProductName(string text) =>
        _productName == SourceName || !text.Contains(SourceName, StringComparison.Ordinal)
            ? text
            : text.Replace(SourceName, _productName, StringComparison.Ordinal)
                .Replace(KeyPrefix + _productName, KeyPrefix + SourceName, StringComparison.Ordinal);

    /// <summary>An English plural ending, which other languages drop.</summary>
    public static string Plural(string ending) => _texts == null ? ending : "";

    // The catalog holds texts without the spaces around them, which join a text to its neighbors.
    private static string? Find(Dictionary<string, string> texts, string text, string? context)
    {
        var body = text.AsSpan().Trim();
        if (body.Length == 0)
            return null;
        var start = text.AsSpan().IndexOf(body[0]);
        var key = body.Length == text.Length ? text : body.ToString();
        string? found = null;
        if (context != null && texts.TryGetValue(context + ContextSeparator + key, out var own))
            found = own;
        else if (texts.TryGetValue(key, out var common))
            found = common;
        if (found == null || body.Length == text.Length)
            return found;
        return string.Concat(text.AsSpan(0, start), found, text.AsSpan(start + body.Length));
    }

    private static Dictionary<string, string> Load(string folder)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var assembly = typeof(Tr).Assembly;
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(folder, StringComparison.Ordinal))
                continue;
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidDataException($"Missing catalog {name}.");
            using var catalog = JsonDocument.Parse(stream);
            if (catalog.RootElement.TryGetProperty("texts", out var common))
                Add(texts, "", common);
            if (!catalog.RootElement.TryGetProperty("in", out var files))
                continue;
            foreach (var file in files.EnumerateObject())
                Add(texts, file.Name + ContextSeparator, file.Value);
        }
        return texts;
    }

    private static void Add(Dictionary<string, string> texts, string prefix, JsonElement entries)
    {
        foreach (var entry in entries.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.String)
                texts[prefix + entry.Name] = entry.Value.GetString()!;
        }
    }
}
