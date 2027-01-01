#nullable enable
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>
/// A card with its name at the top, something small at the right of it, and one control filling the rest.
/// </summary>
internal sealed class SectionCard : Card
{
    private readonly Label heading;

    public SectionCard(string title, Control content, Control? right = null)
    {
        heading = Ui.Section(title);
        var header = right is null ? Ui.Columns(0, [1], heading) : Ui.Columns(Theme.Gap, [1, 0], heading, right);
        header.Dock = DockStyle.Top;
        header.Padding = new Padding(0, 0, 0, Theme.Gap);
        content.Dock = DockStyle.Fill;
        Controls.Add(content);
        Controls.Add(header);
        header.TabIndex = 0;
        content.TabIndex = 1;
    }

    public string Title
    {
        set => heading.Text = value;
    }
}
