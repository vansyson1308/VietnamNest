#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A drop-down menu in the colors and type of the shop pages.</summary>
internal sealed class ShopMenu : ContextMenuStrip
{
    public ShopMenu()
    {
        Font = Theme.Body;
        BackColor = Theme.Surface;
        Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false };
        ShowImageMargin = false;
        // Every press makes a new one, and its windows last until it is disposed. The item's own click
        // comes after this event, so not at once.
        Closed += (_, _) => BeginInvoke(Dispose);
    }

    public ToolStripMenuItem Add(string text, Action onClick, bool isEnabled = true)
    {
        var item = new ToolStripMenuItem(text.Replace("&", "&&"))
        {
            Enabled = isEnabled,
            Padding = new Padding(4, 6, 4, 6),
            ForeColor = Theme.Text,
        };
        item.Click += (_, _) => onClick();
        Items.Add(item);
        return item;
    }

    public void ShowUnder(Control control) => Show(control, new Point(0, control.Height + 2));

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.AccentSoft;
        public override Color MenuItemBorder => Theme.AccentSoft;
        public override Color MenuItemSelectedGradientBegin => Theme.AccentSoft;
        public override Color MenuItemSelectedGradientEnd => Theme.AccentSoft;
        public override Color MenuBorder => Theme.FieldBorder;
        public override Color ToolStripDropDownBackground => Theme.Surface;
    }
}
