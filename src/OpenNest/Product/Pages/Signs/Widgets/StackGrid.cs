#nullable enable
using System.Windows.Forms;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>A group of fields one under another. As high as what is visible in it.</summary>
internal abstract class StackGrid : TableLayoutPanel
{
    protected StackGrid()
    {
        DoubleBuffered = true;
        ColumnCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(0);
    }

    protected void Fill(int gap, params Control[] controls)
    {
        for (var i = 0; i < controls.Length; i++)
            Ui.AddRow(this, controls[i], i == controls.Length - 1 ? 0 : gap);
    }
}
