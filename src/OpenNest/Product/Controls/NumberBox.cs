#nullable enable
using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A number with a unit. Takes "12,5" and "12.5"; says so when it is out of range.</summary>
internal sealed class NumberBox : InputBox
{
    private readonly string unit;
    private double? value;
    private double? lastGood;
    private bool isFilling;

    public NumberBox(string unit = "", double minimum = 0, double maximum = 100_000, int decimals = 2) : base(unit)
    {
        this.unit = unit;
        Minimum = minimum;
        Maximum = maximum;
        Decimals = decimals;
        Input.TextAlign = HorizontalAlignment.Right;
        Input.TextChanged += (_, _) => Read();
        Input.Leave += (_, _) => Tidy();
        Input.KeyDown += StepWithArrows;
    }

    /// <summary>
    /// Raised when the person's typing gives another value, valid or not; never for values set in code.
    /// </summary>
    public event EventHandler? ValueChanged;

    public double Minimum { get; set; }
    public double Maximum { get; set; }
    public int Decimals { get; set; }

    /// <summary>True when an empty field means "work it out" and is no mistake.</summary>
    public bool MayBeEmpty { get; set; }

    /// <summary>
    /// For fields the page works with at once: when the person leaves a mistake behind, the number the page
    /// still uses comes back, so nobody prints a price for another size than the one on screen.
    /// </summary>
    public bool ReturnsToLastGood { get; init; }

    /// <summary>How much an arrow key adds.</summary>
    public double Step { get; set; } = 1;

    /// <summary>What is typed, or null while it is empty or wrong.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double? Value
    {
        get => value;
        set
        {
            isFilling = true;
            this.value = value;
            Input.Text = value is { } number ? NumberText.Format(number, Decimals) : "";
            Error = value is null ? null : Problem(Input.Text, value);
            lastGood = value ?? lastGood;
            isFilling = false;
        }
    }

    public bool IsValid => Error is null && (value is not null || MayBeEmpty);

    private void Read()
    {
        if (isFilling)
            return;
        var typed = NumberText.Parse(Input.Text, unit);
        Error = Problem(Input.Text, typed);
        var next = Error is null ? typed : null;
        if (next == value && Error is null)
            return;
        value = next;
        lastGood = next ?? lastGood;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? Problem(string text, double? typed)
    {
        if (string.IsNullOrWhiteSpace(text))
            return MayBeEmpty ? null : "Gõ một số vào đây.";
        if (typed is not { } number)
            return "Chỉ gõ số, ví dụ 12.5";
        if (number < Minimum)
            return $"Nhỏ nhất là {WithUnit(Minimum)}";
        return number > Maximum ? $"Lớn nhất là {WithUnit(Maximum)}" : null;
    }

    private string WithUnit(double number) => $"{NumberText.Format(number, Decimals)} {unit}".TrimEnd();

    private void Tidy()
    {
        if (value is { } number && Error is null)
            Value = number;
        else if (ReturnsToLastGood && lastGood is { } good)
            Value = good;
    }

    private void StepWithArrows(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is not (Keys.Up or Keys.Down) || value is not { } number)
            return;
        var next = number + (e.KeyCode == Keys.Up ? Step : -Step);
        Input.Text = NumberText.Format(System.Math.Clamp(next, Minimum, Maximum), Decimals);
        Input.SelectionStart = Input.TextLength;
        e.Handled = true;
    }
}
