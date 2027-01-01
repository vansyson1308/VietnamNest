#nullable enable
using System;

namespace OpenNest.Product.Controls;

/// <summary>Plain text in the shop's field frame.</summary>
internal sealed class TextField : InputBox
{
    private bool isFilling;

    public TextField(string hint = "", int lines = 1)
    {
        Hint = hint;
        if (lines > 1)
            Lines = lines;
        Input.TextChanged += (_, _) =>
        {
            if (!isFilling)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Raised when the person types; never for text set through <see cref="Fill"/>.</summary>
    public event EventHandler? ValueChanged;

    /// <summary>What is typed, without spaces around it and with Windows line ends made plain.</summary>
    public string Value => Input.Text.Trim().Replace("\r\n", "\n");

    public void Fill(string text)
    {
        isFilling = true;
        Input.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        isFilling = false;
    }
}
