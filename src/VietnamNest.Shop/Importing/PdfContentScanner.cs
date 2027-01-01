using System.Buffers.Text;
using System.Text;

namespace VietnamNest.Shop.Importing;

internal enum PdfTokenKind
{
    Number,
    Name,
    Text,
    List,
    Dictionary,
    Other,
}

/// <summary>One operand of a page's drawing steps.</summary>
internal readonly record struct PdfToken(PdfTokenKind Kind, double Number, string Word, byte[]? Bytes,
    IReadOnlyList<PdfToken>? Items);

/// <summary>Splits the drawing steps of a PDF page into operators with their operands.</summary>
internal sealed class PdfContentScanner(byte[] data)
{
    private const int DeepestList = 16;
    private const int MostOperands = 4096;
    private static readonly PdfToken Nothing = new(PdfTokenKind.Other, 0, "", null, null);

    private int position;

    /// <summary>The next operator, its operands left in the list; null at the end.</summary>
    public string? Next(List<PdfToken> operands)
    {
        operands.Clear();
        while (true)
        {
            SkipSpace();
            if (position >= data.Length)
                return null;
            if (IsWord(data[position]))
            {
                var word = Word();
                if (word is "true" or "false" or "null")
                    operands.Add(Nothing);
                else
                    return word;
            }
            else
            {
                operands.Add(Operand(0));
                if (operands.Count > MostOperands)
                    operands.RemoveAt(0);
            }
        }
    }

    /// <summary>Passes over a picture written between the drawing steps, after its BI operator.</summary>
    public void SkipInlineImage()
    {
        while (position + 3 < data.Length)
        {
            if (data[position] == 'E' && data[position + 1] == 'I' && IsSpace(data[position - 1])
                && IsSpace(data[position + 2]))
            {
                position += 2;
                return;
            }
            position++;
        }
        position = data.Length;
    }

    private PdfToken Operand(int depth)
    {
        var first = data[position];
        if (first == '/')
            return new PdfToken(PdfTokenKind.Name, 0, Name(), null, null);
        if (first == '(')
            return new PdfToken(PdfTokenKind.Text, 0, "", Literal(), null);
        if (first == '<' && position + 1 < data.Length && data[position + 1] == '<')
        {
            position += 2;
            return new PdfToken(PdfTokenKind.Dictionary, 0, "", null, Items('>', depth));
        }
        if (first == '<')
            return new PdfToken(PdfTokenKind.Text, 0, "", Hex(), null);
        if (first == '[')
        {
            position++;
            return new PdfToken(PdfTokenKind.List, 0, "", null, Items(']', depth));
        }
        if (Number() is { } number)
            return new PdfToken(PdfTokenKind.Number, number, "", null, null);
        position++;
        return Nothing;
    }

    private List<PdfToken> Items(char end, int depth)
    {
        var items = new List<PdfToken>();
        while (true)
        {
            SkipSpace();
            if (position >= data.Length)
                return items;
            if (data[position] == end)
            {
                position += end == '>' ? 2 : 1;
                return items;
            }
            if (depth >= DeepestList)
                position++;
            else if (IsWord(data[position]))
                items.Add(Nothing with { Word = Word() });
            else
                items.Add(Operand(depth + 1));
        }
    }

    private double? Number()
    {
        var start = position;
        var end = position;
        while (end < data.Length && (char.IsAsciiDigit((char)data[end]) || data[end] is (byte)'+' or (byte)'-'
            or (byte)'.'))
            end++;
        if (end == start)
            return null;
        position = end;

        // Some writers put two signs, or a minus sign inside a number.
        while (start + 1 < end && data[start] is (byte)'+' or (byte)'-' && data[start + 1] is (byte)'+' or (byte)'-')
            start++;
        if (data[start] == '+')
            start++;
        return Utf8Parser.TryParse(data.AsSpan(start, end - start), out double value, out _) ? value : 0;
    }

    private string Name()
    {
        var name = new StringBuilder();
        position++;
        while (position < data.Length && !IsSpace(data[position]) && !IsDelimiter(data[position]))
        {
            if (data[position] == '#' && position + 2 < data.Length
                && Digit(data[position + 1]) is >= 0 and var high && Digit(data[position + 2]) is >= 0 and var low)
            {
                name.Append((char)(high * 16 + low));
                position += 3;
            }
            else
            {
                name.Append((char)data[position++]);
            }
        }
        return name.ToString();
    }

    private byte[] Literal()
    {
        var bytes = new List<byte>();
        var open = 1;
        position++;
        while (position < data.Length)
        {
            var next = data[position++];
            if (next == '\\' && position < data.Length)
            {
                Escape(bytes);
                continue;
            }
            if (next == '(')
                open++;
            else if (next == ')' && --open == 0)
                break;
            bytes.Add(next);
        }
        return [.. bytes];
    }

    private void Escape(List<byte> bytes)
    {
        var code = data[position++];
        if (code is >= (byte)'0' and <= (byte)'7')
        {
            var value = code - '0';
            for (var i = 0; i < 2 && position < data.Length && data[position] is >= (byte)'0' and <= (byte)'7'; i++)
                value = value * 8 + data[position++] - '0';
            bytes.Add((byte)value);
            return;
        }
        if (code is (byte)'\r' or (byte)'\n')
            return;
        bytes.Add(code switch
        {
            (byte)'n' or (byte)'r' or (byte)'t' or (byte)'b' or (byte)'f' => (byte)' ',
            _ => code,
        });
    }

    private byte[] Hex()
    {
        var digits = new List<int>();
        position++;
        while (position < data.Length && data[position] != '>')
        {
            if (Digit(data[position++]) is >= 0 and var digit)
                digits.Add(digit);
        }
        position++;
        if (digits.Count % 2 == 1)
            digits.Add(0);
        return digits.Chunk(2).Select(pair => (byte)(pair[0] * 16 + pair[1])).ToArray();
    }

    private string Word()
    {
        var start = position;
        while (position < data.Length && !IsSpace(data[position]) && !IsDelimiter(data[position]))
            position++;
        return Encoding.ASCII.GetString(data, start, position - start);
    }

    private void SkipSpace()
    {
        while (position < data.Length)
        {
            if (data[position] == '%')
            {
                while (position < data.Length && data[position] is not ((byte)'\r' or (byte)'\n'))
                    position++;
            }
            else if (IsSpace(data[position]))
            {
                position++;
            }
            else
            {
                return;
            }
        }
    }

    private static int Digit(byte value) => value switch
    {
        >= (byte)'0' and <= (byte)'9' => value - '0',
        >= (byte)'A' and <= (byte)'F' => value - 'A' + 10,
        >= (byte)'a' and <= (byte)'f' => value - 'a' + 10,
        _ => -1,
    };

    private static bool IsWord(byte value) => char.IsAsciiLetter((char)value) || value is (byte)'\'' or (byte)'"';

    private static bool IsSpace(byte value) => value is 0 or 9 or 10 or 12 or 13 or 32;

    private static bool IsDelimiter(byte value) => value is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>'
        or (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';
}
