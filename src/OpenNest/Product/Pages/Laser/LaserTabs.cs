#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product.Pages.Laser;

/// <summary>A few names in a row, one of them chosen: the views of one and the same order.</summary>
internal sealed class LaserTabs : FlowLayoutPanel
{
    private static readonly ButtonLook Chosen = new(Theme.AccentSoft, Theme.AccentSoft, Theme.Border, Theme.Accent,
        Theme.Accent);

    private static readonly ButtonLook Other = new(Theme.Surface, Theme.Sunken, Theme.Border, Theme.Muted,
        Theme.Border);

    private readonly List<ShopButton> buttons = [];
    private int selectedIndex;

    public LaserTabs(params string[] names)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Margin = new Padding(0);
        foreach (var name in names)
        {
            var index = buttons.Count;
            var button = new ShopButton(name, Other);
            button.Click += (_, _) => Pick(index);
            buttons.Add(button);
            Controls.Add(button);
        }
        buttons[^1].Margin = new Padding(0);
        SelectedIndex = 0;
    }

    /// <summary>Raised when the person picks another name; never for a choice made in code.</summary>
    public event EventHandler? Picked;

    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            selectedIndex = value;
            for (var i = 0; i < buttons.Count; i++)
            {
                buttons[i].Look = i == value ? Chosen : Other;
                buttons[i].AccessibleDescription = i == value ? "Đang chọn" : "";
            }
        }
    }

    public void Rename(int index, string name)
    {
        if (buttons[index].Text != name)
            buttons[index].Text = name;
    }

    private void Pick(int index)
    {
        if (index == selectedIndex)
            return;
        SelectedIndex = index;
        Picked?.Invoke(this, EventArgs.Empty);
    }
}
