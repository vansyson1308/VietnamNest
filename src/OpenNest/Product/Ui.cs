#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product;

/// <summary>Short ways to build the same few layouts, so pages read as what they show.</summary>
internal static class Ui
{
    private static readonly ToolTip Tips = new() { InitialDelay = 400, AutoPopDelay = 15_000 };

    /// <summary>A label that takes the width it gets and as many lines as it needs.</summary>
    public static Label Text(string text, Font? font = null, Color? color = null) => new()
    {
        Text = text,
        Font = font ?? Theme.Body,
        ForeColor = color ?? Theme.Text,
        AutoSize = true,
        UseMnemonic = false,
        Margin = new Padding(0),
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
    };

    public static Label Muted(string text) => Text(text, Theme.Small, Theme.Muted);

    public static Label Section(string text) => Text(text, Theme.Section);

    /// <summary>A label above its field.</summary>
    public static Control Field(string label, Control field)
    {
        field.AccessibleName ??= label;
        var stack = Stack(4, Text(label, Theme.Small, Theme.Muted), field);
        stack.Margin = new Padding(0);
        return stack;
    }

    /// <summary>Controls one under another, each as wide as the stack and as high as it needs.</summary>
    public static TableLayoutPanel Stack(int gap, params Control[] controls)
    {
        var stack = new LayoutGrid { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < controls.Length; i++)
            AddRow(stack, controls[i], i == controls.Length - 1 ? 0 : gap);
        return stack;
    }

    /// <summary>Adds one more control at the bottom of a <see cref="Stack"/>.</summary>
    public static void AddRow(TableLayoutPanel stack, Control control, int gapBelow = 0)
    {
        control.Anchor = control is ShopButton ? AnchorStyles.Left : AnchorStyles.Left | AnchorStyles.Right;
        control.Margin = new Padding(0, 0, 0, gapBelow);
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowCount = stack.RowStyles.Count;
        stack.Controls.Add(control, 0, stack.RowCount - 1);
    }

    /// <summary>Controls side by side, each keeping its own width, centered on one line.</summary>
    public static TableLayoutPanel Row(int gap, params Control[] controls) => Columns(gap, [], controls);

    /// <summary>
    /// Controls side by side. A width above zero shares the free space in that proportion, zero keeps the
    /// control's own width; missing widths count as zero.
    /// </summary>
    public static TableLayoutPanel Columns(int gap, IReadOnlyList<int> shares, params Control[] controls)
    {
        var row = new LayoutGrid
        {
            ColumnCount = controls.Length,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        for (var i = 0; i < controls.Length; i++)
        {
            var share = i < shares.Count ? shares[i] : 0;
            row.ColumnStyles.Add(share > 0
                ? new ColumnStyle(SizeType.Percent, share)
                : new ColumnStyle(SizeType.AutoSize));
            var control = controls[i];
            control.Anchor = share > 0 ? AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Left;
            // Labeled fields line up by their labels, also when one of them grows an error line.
            if (control is TableLayoutPanel)
                control.Anchor |= AnchorStyles.Top;
            control.Margin = MarginOf(i, controls.Length, gap, shares.Count == controls.Length && !shares.Contains(0));
            row.Controls.Add(control, i, 0);
        }
        return row;
    }

    /// <summary>The gap after a control. Columns that share all the width split it, so equal ones look equal.</summary>
    private static Padding MarginOf(int at, int count, int gap, bool isShared)
    {
        if (!isShared)
            return new Padding(0, 0, at == count - 1 ? 0 : gap, 0);
        var left = gap * at / count;
        return new Padding(left, 0, gap * (count - 1) / count - left, 0);
    }

    public static void Tip(Control control, string text)
    {
        Tips.SetToolTip(control, text);
        // The tip would hold on to the control, and through it to its whole window, until the app ends.
        control.Disposed -= ForgetTip;
        control.Disposed += ForgetTip;
    }

    private static void ForgetTip(object? sender, EventArgs e) => Tips.SetToolTip((Control)sender!, null);

    public static string TipOf(Control control) => Tips.GetToolTip(control) ?? "";

    /// <summary>Answers questions in place of the person, for tests: they cannot press a dialog's button.</summary>
    internal static Func<string, DialogResult>? Answer { get; set; }

    /// <summary>A yes or no question whose button says what will happen. Esc is always "no".</summary>
    public static bool Ask(Control owner, string question, string yes, string no = "Thôi") =>
        ShowMessage(owner, question, yes, no, null) == DialogResult.OK;

    /// <summary>
    /// Asks about work not saved: OK to save it, No to drop it, Cancel (also Esc) to stay.
    /// </summary>
    public static DialogResult AskToSave(Control owner, string question) =>
        ShowMessage(owner, question, "Lưu", "Ở lại", "Không lưu");

    public static void Tell(Control owner, string message) => ShowMessage(owner, message, "Đã hiểu", null, null);

    private static DialogResult ShowMessage(Control owner, string text, string confirm, string? cancel, string? other)
    {
        if (Answer is not null)
            return Answer(text);
        using var dialog = new MessageDialog(text, confirm, cancel, other);
        return dialog.ShowDialog(owner.FindForm());
    }

    /// <summary>
    /// Runs something that reads or writes the shop's data and shows what went wrong, if anything did.
    /// Returns false when it failed.
    /// </summary>
    public static bool Try(Control owner, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (ShopDataException error)
        {
            Tell(owner, error.Message);
            return false;
        }
    }
}

/// <summary>A table layout that does not flicker and keeps the height its texts need.</summary>
internal sealed class LayoutGrid : TableLayoutPanel
{
    private (Size Size, int Needed) lastAsked;

    public LayoutGrid()
    {
        DoubleBuffered = true;
        Margin = new Padding(0);
    }

    /// <summary>
    /// A docked table is given its height before the texts in it wrap at the new width, and nothing asks
    /// again, so the last line could be cut off.
    /// </summary>
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (!AutoSize || Dock is not (DockStyle.Top or DockStyle.Bottom) || !IsHandleCreated || Width == 0)
            return;
        var needed = GetPreferredSize(new Size(Width, 0)).Height;
        if (needed == Height || lastAsked == (Size, needed))
            return;
        lastAsked = (Size, needed);
        BeginInvoke(() => Parent?.PerformLayout(this, nameof(PreferredSize)));
    }
}
