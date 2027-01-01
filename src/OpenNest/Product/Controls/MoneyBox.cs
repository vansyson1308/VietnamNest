#nullable enable
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>An amount in dong. Groups digits while typing and understands "1.5tr", "1tr5" and "250k".</summary>
internal sealed class MoneyBox : InputBox
{
    private long? value;
    private bool isFilling;
    private int lengthBefore;

    public MoneyBox(string unit = "đ") : base(unit)
    {
        Input.TextAlign = HorizontalAlignment.Right;
        Input.TextChanged += (_, _) => Read();
        Input.Leave += (_, _) => Tidy();
        Input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                Tidy();
        };
    }

    /// <summary>Raised when the person's typing gives another amount; never for values set in code.</summary>
    public event EventHandler? ValueChanged;

    public long Minimum { get; set; }

    /// <summary>True when an empty field means "no price" and is no mistake.</summary>
    public bool MayBeEmpty { get; set; }

    /// <summary>What is typed in dong, or null while it is empty or wrong.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public long? Value
    {
        get => value;
        set
        {
            this.value = value;
            Fill(value is { } amount ? MoneyText.Format(amount) : "");
            Error = null;
        }
    }

    public bool IsValid => Error is null && (value is not null || MayBeEmpty);

    private void Read()
    {
        if (isFilling)
            return;
        GroupDigits();
        lengthBefore = Input.TextLength;
        var typed = MoneyText.Parse(Input.Text);
        // "1.5" is on its way to "1.5tr", so it is no mistake until the person moves on.
        Error = typed is null && LooksLikeDecimal(Input.Text) ? null : Problem(Input.Text, typed);
        var next = Error is null ? typed : null;
        if (next == value && Error is null)
            return;
        value = next;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? Problem(string text, long? typed)
    {
        if (string.IsNullOrWhiteSpace(text))
            return MayBeEmpty ? null : "Gõ số tiền vào đây.";
        if (typed is not { } amount)
            return "Gõ số tiền, ví dụ 1500000, 1.5tr hoặc 250k";
        return amount < Minimum ? $"Ít nhất là {MoneyText.Format(Minimum)} đ" : null;
    }

    /// <summary>Puts the dots in while only digits are typed, keeping the cursor after the same digit.</summary>
    private void GroupDigits()
    {
        var text = Input.Text;
        if (text.Length == 0 || !text.All(character => char.IsAsciiDigit(character) || character == '.')
            || (text.Length > lengthBefore && LooksLikeDecimal(text))
            || MoneyText.Parse(string.Concat(text.Where(char.IsAsciiDigit))) is not { } amount)
        {
            return;
        }
        var grouped = MoneyText.Format(amount);
        if (grouped == text)
            return;
        var digitsAfter = text[Input.SelectionStart..].Count(char.IsAsciiDigit);
        Fill(grouped);
        var at = grouped.Length;
        for (; at > 0 && digitsAfter > 0; at--)
            digitsAfter -= char.IsAsciiDigit(grouped[at - 1]) ? 1 : 0;
        Input.SelectionStart = at;
    }

    /// <summary>One separator with fewer than three digits after it: not a thousands separator.</summary>
    private static bool LooksLikeDecimal(string text)
    {
        var point = text.IndexOfAny(['.', ',']);
        return point > 0 && point == text.LastIndexOfAny(['.', ',']) && text.Length - point - 1 < 3
            && text.All(character => char.IsAsciiDigit(character) || character is '.' or ',');
    }

    private void Tidy()
    {
        if (value is { } amount && Error is null)
            Fill(MoneyText.Format(amount));
        else
            Error = Problem(Input.Text, value);
    }

    private void Fill(string text)
    {
        isFilling = true;
        Input.Text = text;
        lengthBefore = text.Length;
        isFilling = false;
    }
}
