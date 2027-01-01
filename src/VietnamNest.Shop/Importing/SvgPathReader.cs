using System.Globalization;
using Clipper2Lib;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Reads SVG path data, whose numbers may run together ("1-2.5.5"). Stops at the first thing it
/// cannot read and keeps what came before, as browsers do.
/// </summary>
internal sealed class SvgPathReader(string text, OutlineBuilder? outline)
{
    private int position;

    public void Read()
    {
        var command = '\0';
        var previous = '\0';
        var control = new PointD(0, 0);
        while (true)
        {
            SkipSpace();
            if (position >= text.Length)
                return;
            if (char.IsAsciiLetter(text[position]))
                command = text[position++];
            else if (command is '\0' or 'Z' or 'z')
                return;
            else if (command is 'M' or 'm')
                command = command == 'M' ? 'L' : 'l';
            if (!Step(command, previous, ref control))
                return;
            previous = char.ToUpperInvariant(command);
        }
    }

    private bool Step(char command, char previous, ref PointD control)
    {
        var pen = outline!.Pen;
        var origin = char.IsLower(command) ? pen : new PointD(0, 0);
        PointD end;
        switch (char.ToUpperInvariant(command))
        {
            case 'Z':
                outline.Close();
                return true;
            case 'M' when TryPoint(origin, out end):
                outline.MoveTo(end);
                return true;
            case 'L' when TryPoint(origin, out end):
                outline.LineTo(end);
                return true;
            case 'H' when TryNumber(out var x):
                outline.LineTo(new PointD(x + origin.x, pen.y));
                return true;
            case 'V' when TryNumber(out var y):
                outline.LineTo(new PointD(pen.x, y + origin.y));
                return true;
            case 'C' when TryPoint(origin, out var first) && TryPoint(origin, out var second)
                && TryPoint(origin, out end):
                control = second;
                outline.CurveTo(first, second, end);
                return true;
            case 'S' when TryPoint(origin, out var second) && TryPoint(origin, out end):
                var mirrored = previous is 'C' or 'S' ? pen.Times(2).Minus(control) : pen;
                control = second;
                outline.CurveTo(mirrored, second, end);
                return true;
            case 'Q' when TryPoint(origin, out var middle) && TryPoint(origin, out end):
                control = middle;
                outline.QuadraticTo(middle, end);
                return true;
            case 'T' when TryPoint(origin, out end):
                control = previous is 'Q' or 'T' ? pen.Times(2).Minus(control) : pen;
                outline.QuadraticTo(control, end);
                return true;
            case 'A' when TryNumber(out var rx) && TryNumber(out var ry) && TryNumber(out var turn)
                && TryFlag(out var large) && TryFlag(out var sweep) && TryPoint(origin, out end):
                outline.ArcTo(rx, ry, turn * Math.PI / 180, large, sweep, end);
                return true;
            default:
                return false;
        }
    }

    public bool TryNumber(out double value)
    {
        SkipSpace();
        var start = position;
        if (position < text.Length && text[position] is '+' or '-')
            position++;
        var digits = SkipDigits();
        if (position < text.Length && text[position] == '.')
        {
            position++;
            digits += SkipDigits();
        }
        if (digits > 0 && position < text.Length && text[position] is 'e' or 'E')
            SkipExponent();
        value = 0;
        return digits > 0 && double.TryParse(text.AsSpan(start, position - start), NumberStyles.Float,
            CultureInfo.InvariantCulture, out value);
    }

    private void SkipExponent()
    {
        var mark = position++;
        if (position < text.Length && text[position] is '+' or '-')
            position++;
        if (SkipDigits() == 0)
            position = mark;
    }

    private bool TryPoint(PointD origin, out PointD point)
    {
        point = default;
        if (!TryNumber(out var x) || !TryNumber(out var y))
            return false;
        point = new PointD(x + origin.x, y + origin.y);
        return true;
    }

    private bool TryFlag(out bool flag)
    {
        SkipSpace();
        flag = position < text.Length && text[position] == '1';
        return position < text.Length && text[position++] is '0' or '1';
    }

    private int SkipDigits()
    {
        var start = position;
        while (position < text.Length && char.IsAsciiDigit(text[position]))
            position++;
        return position - start;
    }

    private void SkipSpace()
    {
        while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] == ','))
            position++;
    }
}
