using Clipper2Lib;

namespace VietnamNest.Shop.Fonts;

/// <summary>Runs the small drawing programs (Type 2 charstrings) PostScript fonts keep their letters as.</summary>
internal sealed class CharStringInterpreter(
    CffIndex globalSubroutines, CffIndex subroutines, Func<int, FontData?> accentPart)
{
    private const int StackSize = 513;
    private const int DeepestCall = 10;
    private const int MostOperations = 200_000;
    private const int TransientSize = 32;

    private readonly OutlineBuilder builder = new();
    private readonly double[] stack = new double[StackSize];
    private readonly double[] transient = new double[TransientSize];
    private int count;
    private int hints;
    private int operations;
    private bool hasReadWidth;
    private bool isAccentPart;

    public GlyphOutline Run(FontData program)
    {
        Execute(program, 0);
        return builder.Build();
    }

    /// <summary>True once the letter is finished.</summary>
    private bool Execute(FontData program, int depth)
    {
        if (depth > DeepestCall)
            throw FontException.Damaged();
        for (var at = 0; at < program.Length;)
        {
            if (++operations > MostOperations)
                throw FontException.Damaged();
            var code = program.U8(at++);
            if (code is 28 or >= 32)
            {
                Push(ReadNumber(program, code, ref at));
                continue;
            }
            switch (code)
            {
                case 10:
                    if (Call(subroutines, depth))
                        return true;
                    break;
                case 29:
                    if (Call(globalSubroutines, depth))
                        return true;
                    break;
                case 11:
                    return false;
                case 12:
                    ExecuteEscape(program.U8(at++));
                    break;
                case 14:
                    EndLetter(depth);
                    return true;
                case 19 or 20:
                    AddHints();
                    at += (hints + 7) / 8;
                    break;
                default:
                    Draw(code);
                    count = 0;
                    break;
            }
        }
        return false;
    }

    private static double ReadNumber(FontData program, int code, ref int at)
    {
        switch (code)
        {
            case 28:
                at += 2;
                return program.I16(at - 2);
            case <= 246:
                return code - 139;
            case <= 250:
                return (code - 247) * 256 + program.U8(at++) + 108;
            case <= 254:
                return -(code - 251) * 256 - program.U8(at++) - 108;
            default:
                at += 4;
                return (int)program.U32(at - 4) / 65536.0;
        }
    }

    private bool Call(CffIndex routines, int depth)
    {
        var bias = routines.Count < 1240 ? 107 : routines.Count < 33900 ? 1131 : 32768;
        return Execute(routines[(int)Pop() + bias], depth + 1);
    }

    private void Draw(int code)
    {
        switch (code)
        {
            case 1 or 3 or 18 or 23:
                AddHints();
                break;
            case 4:
                SkipWidth(count > 1);
                MoveBy(0, Argument(0));
                break;
            case 5:
                DrawLines(0, count);
                break;
            case 6 or 7:
                DrawSquareLines(code == 6);
                break;
            case 8:
                DrawCurves(0, count);
                break;
            case 21:
                SkipWidth(count > 2);
                MoveBy(Argument(0), Argument(1));
                break;
            case 22:
                SkipWidth(count > 1);
                MoveBy(Argument(0), 0);
                break;
            case 24:
                DrawCurves(0, count - 2);
                DrawLines(count - 2, count);
                break;
            case 25:
                DrawLines(0, count - 6);
                DrawCurves(count - 6, count);
                break;
            case 26:
                DrawUprightCurves();
                break;
            case 27:
                DrawLevelCurves();
                break;
            case 30 or 31:
                DrawTurningCurves(code == 31);
                break;
        }
    }

    private void AddHints()
    {
        SkipWidth(count % 2 == 1);
        hints += count / 2;
        count = 0;
    }

    /// <summary>The first operator may carry the letter's width ahead of its own numbers.</summary>
    private void SkipWidth(bool isThere)
    {
        if (!hasReadWidth && isThere)
        {
            Array.Copy(stack, 1, stack, 0, count - 1);
            count--;
        }
        hasReadWidth = true;
    }

    private void EndLetter(int depth)
    {
        SkipWidth(count is 1 or 5);
        if (count < 4 || isAccentPart)
            return;
        var (dx, dy) = (Argument(0), Argument(1));
        var (letter, accent) = (accentPart((int)Argument(2)), accentPart((int)Argument(3)));
        isAccentPart = true;
        DrawPart(letter, 0, 0, depth);
        DrawPart(accent, dx, dy, depth);
    }

    private void DrawPart(FontData? program, double x, double y, int depth)
    {
        if (program is not { } code)
            return;
        (count, hints, hasReadWidth) = (0, 0, false);
        builder.MoveTo(new PointD(x, y));
        Execute(code, depth + 1);
    }

    private void DrawLines(int from, int to)
    {
        for (var i = from; i + 2 <= to; i += 2)
            LineBy(Argument(i), Argument(i + 1));
    }

    private void DrawSquareLines(bool isLevel)
    {
        for (var i = 0; i < count; i++, isLevel = !isLevel)
            LineBy(isLevel ? stack[i] : 0, isLevel ? 0 : stack[i]);
    }

    private void DrawCurves(int from, int to)
    {
        for (var i = from; i + 6 <= to; i += 6)
        {
            CurveBy(Argument(i), Argument(i + 1), Argument(i + 2), Argument(i + 3), Argument(i + 4),
                Argument(i + 5));
        }
    }

    private void DrawUprightCurves()
    {
        var i = count % 2;
        var sideways = i == 1 ? stack[0] : 0;
        for (; i + 4 <= count; i += 4, sideways = 0)
            CurveBy(sideways, stack[i], stack[i + 1], stack[i + 2], 0, stack[i + 3]);
    }

    private void DrawLevelCurves()
    {
        var i = count % 2;
        var upward = i == 1 ? stack[0] : 0;
        for (; i + 4 <= count; i += 4, upward = 0)
            CurveBy(stack[i], upward, stack[i + 1], stack[i + 2], stack[i + 3], 0);
    }

    private void DrawTurningCurves(bool startsLevel)
    {
        for (var i = 0; i + 4 <= count; i += 4, startsLevel = !startsLevel)
        {
            var last = count - i == 5 ? stack[i + 4] : 0;
            if (startsLevel)
                CurveBy(stack[i], 0, stack[i + 1], stack[i + 2], last, stack[i + 3]);
            else
                CurveBy(0, stack[i], stack[i + 1], stack[i + 2], stack[i + 3], last);
        }
    }

    private void ExecuteEscape(int code)
    {
        if (code is >= 34 and <= 37)
        {
            DrawFlex(code);
            count = 0;
            return;
        }
        Calculate(code);
    }

    private void DrawFlex(int code)
    {
        switch (code)
        {
            case 34:
                CurveBy(Argument(0), 0, Argument(1), Argument(2), Argument(3), 0);
                CurveBy(Argument(4), 0, Argument(5), -Argument(2), Argument(6), 0);
                break;
            case 35:
                DrawCurves(0, 12);
                break;
            case 36:
                CurveBy(Argument(0), Argument(1), Argument(2), Argument(3), Argument(4), 0);
                CurveBy(Argument(5), 0, Argument(6), Argument(7), Argument(8),
                    -(Argument(1) + Argument(3) + Argument(7)));
                break;
            default:
                var dx = Argument(0) + Argument(2) + Argument(4) + Argument(6) + Argument(8);
                var dy = Argument(1) + Argument(3) + Argument(5) + Argument(7) + Argument(9);
                var endsLevel = Math.Abs(dx) > Math.Abs(dy);
                DrawCurves(0, 6);
                CurveBy(Argument(6), Argument(7), Argument(8), Argument(9),
                    endsLevel ? Argument(10) : -dx, endsLevel ? -dy : Argument(10));
                break;
        }
    }

    private void Calculate(int code)
    {
        switch (code)
        {
            case 3:
                Combine((a, b) => a != 0 && b != 0 ? 1 : 0);
                break;
            case 4:
                Combine((a, b) => a != 0 || b != 0 ? 1 : 0);
                break;
            case 5:
                Push(Pop() == 0 ? 1 : 0);
                break;
            case 9:
                Push(Math.Abs(Pop()));
                break;
            case 10:
                Combine((a, b) => a + b);
                break;
            case 11:
                Combine((a, b) => a - b);
                break;
            case 12:
                Combine((a, b) => b != 0 ? a / b : throw FontException.Damaged());
                break;
            case 14:
                Push(-Pop());
                break;
            case 15:
                Combine((a, b) => a == b ? 1 : 0);
                break;
            case 18:
                Pop();
                break;
            case 20:
                var slot = TransientSlot();
                transient[slot] = Pop();
                break;
            case 21:
                Push(transient[TransientSlot()]);
                break;
            case 22:
                var (right, left, second, first) = (Pop(), Pop(), Pop(), Pop());
                Push(left <= right ? first : second);
                break;
            case 23:
                Push(0.5);
                break;
            case 24:
                Combine((a, b) => a * b);
                break;
            case 26:
                Push(Math.Sqrt(Math.Max(0, Pop())));
                break;
            case 27:
                var top = Pop();
                Push(top);
                Push(top);
                break;
            case 28:
                var (upper, lower) = (Pop(), Pop());
                Push(upper);
                Push(lower);
                break;
            case 29:
                var depth = Math.Max(0, (int)Pop());
                Push(Argument(count - 1 - depth));
                break;
            case 30:
                Roll();
                break;
            default:
                count = 0;
                break;
        }
    }

    private void Combine(Func<double, double, double> operation)
    {
        var (b, a) = (Pop(), Pop());
        Push(operation(a, b));
    }

    private int TransientSlot()
    {
        var slot = (int)Pop();
        return slot is >= 0 and < TransientSize ? slot : throw FontException.Damaged();
    }

    private void Roll()
    {
        var (shift, size) = ((int)Pop(), (int)Pop());
        if (size <= 0 || size > count)
            throw FontException.Damaged();
        var rolled = stack.AsSpan(count - size, size);
        var copy = rolled.ToArray();
        var start = ((shift % size) + size) % size;
        for (var i = 0; i < size; i++)
            rolled[(i + start) % size] = copy[i];
    }

    private void MoveBy(double dx, double dy) => builder.MoveTo(Shift(builder.At, dx, dy));

    private void LineBy(double dx, double dy) => builder.LineTo(Shift(builder.At, dx, dy));

    private void CurveBy(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
    {
        var first = Shift(builder.At, dx1, dy1);
        var second = Shift(first, dx2, dy2);
        builder.CurveTo(first, second, Shift(second, dx3, dy3));
    }

    private static PointD Shift(PointD point, double dx, double dy) => new(point.x + dx, point.y + dy);

    private double Argument(int index) =>
        index >= 0 && index < count ? stack[index] : throw FontException.Damaged();

    private void Push(double value)
    {
        if (count == StackSize)
            throw FontException.Damaged();
        stack[count++] = value;
    }

    private double Pop() => count > 0 ? stack[--count] : throw FontException.Damaged();
}
