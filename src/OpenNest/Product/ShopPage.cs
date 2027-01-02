#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>
/// One page of the shop window. Put buttons in <see cref="Actions"/> and everything else in
/// <see cref="Body"/>. A page is made once and keeps its state while others are shown.
/// </summary>
internal class ShopPage : UserControl
{
    private const int HeaderHeight = 68;

    /// <summary>Below this width the page has thinner margins.</summary>
    private const int NarrowBelow = 1100;

    private readonly Label heading;
    private readonly List<BackgroundRead> reads = [];
    private bool hasOwnMargins;

    protected ShopPage(IShopHost host, string title)
    {
        Host = host;
        Title = title;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Theme.Page;
        Font = Theme.Body;
        Dock = DockStyle.Fill;
        heading = Ui.Text(title, Theme.Title);
        heading.Anchor = AnchorStyles.Left;
        Actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
        };
        Header = Ui.Columns(Theme.Space, [1, 0], heading, Actions);
        Header.AutoSize = false;
        Header.Dock = DockStyle.Top;
        Header.Height = HeaderHeight;
        Header.Padding = new Padding(Theme.Wide, Theme.Space, Theme.Wide, Theme.Space);
        Header.RowStyles[0] = new RowStyle(SizeType.Percent, 100);
        Actions.Anchor = AnchorStyles.Right;
        Body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Wide, 0, Theme.Wide, Theme.Wide) };
        Controls.Add(Body);
        Controls.Add(Header);
        Header.TabIndex = 1;
        Body.TabIndex = 0;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // Called by the base class before the parts below exist.
        if (Body is null || Width == 0 || hasOwnMargins)
            return;
        var side = Width < NarrowBelow ? Theme.Space : Theme.Wide;
        if (Body.Padding.Left == side)
            return;
        Body.Padding = new Padding(side, 0, side, side);
        Header.Padding = new Padding(side, Theme.Space, side, Theme.Space);
    }

    /// <summary>For a page without a header that keeps the same margins at every width.</summary>
    protected void HideHeader(Padding margins)
    {
        hasOwnMargins = true;
        Header.Visible = false;
        Body.Padding = margins;
    }

    /// <summary>Shown above the page.</summary>
    public string Title { get; }

    protected IShopHost Host { get; }
    protected ShopSession Session => Host.Session;

    /// <summary>The strip with the title and <see cref="Actions"/>. Hide it to use the whole height.</summary>
    protected TableLayoutPanel Header { get; }

    /// <summary>Buttons at the upper right, filled from the left.</summary>
    protected FlowLayoutPanel Actions { get; }

    protected Panel Body { get; }

    /// <summary>The guide's topic for what is on screen, when the page's own is not close enough.</summary>
    public virtual string? HelpTopic => null;

    /// <summary>True while something is read for this page; tests wait for it.</summary>
    internal bool IsLoading => reads.Any(read => read.IsRunning);

    protected BackgroundRead NewRead()
    {
        var read = new BackgroundRead(this);
        reads.Add(read);
        return read;
    }

    /// <summary>Changes the title on screen, for example to the number of the open order.</summary>
    protected void SetHeading(string text) => heading.Text = text;

    /// <summary>Called each time the page comes on screen: read again what other pages may have changed.</summary>
    public virtual void OnShown()
    {
    }

    /// <summary>Asked before another page is shown. The page keeps its state, so this is usually true.</summary>
    public virtual bool CanLeave() => true;

    /// <summary>Asked before the window closes, also when the page is not on screen. Offer to save here.</summary>
    public virtual bool CanClose() => true;

    /// <summary>Starts an empty order. Only the two order pages do this.</summary>
    public virtual void StartNew()
    {
    }

    /// <summary>Opens a saved order. Only the two order pages do this.</summary>
    public virtual void OpenOrder(Order order)
    {
    }

    /// <summary>Ctrl+N, Ctrl+S, Ctrl+P and any other key the page wants first. True when it was used.</summary>
    public virtual bool HandleShortcut(Keys keys) => false;
}
