#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenNest.Forms;
using OpenNest.Help;
using OpenNest.Properties;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>The window the app opens in. The original nesting window opens from it, beside it.</summary>
internal sealed class ShopWindow : Form
{
    private readonly ShopShell shell;
    private MainForm? advanced;

    public ShopWindow(ShopSession session)
    {
        Text = "VietnamNest";
        Icon = Resources.app_icon;
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        BackColor = Theme.Page;
        KeyPreview = true;
        PlaceOnScreen();
        shell = new ShopShell(session) { Dock = DockStyle.Fill };
        shell.AdvancedRequested += (_, _) => OpenAdvanced();
        shell.HelpRequested += (_, _) => HelpTopics.Show(this, HelpTopics.Home);
        shell.AboutRequested += (_, _) => AboutDialog.Show(this, session.Folder.Root);
        Controls.Add(shell);
        Load += (_, _) => shell.GoTo(PageId.Home);
    }

    internal ShopShell Shell => shell;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        // The nesting window asks about its own unsaved work; if it stays, so does this one.
        if (!e.Cancel && advanced is { IsDisposed: false })
            advanced.Close();
        e.Cancel |= advanced is { IsDisposed: false } || !shell.CanClose();
    }

    private void OpenAdvanced()
    {
        if (advanced is null or { IsDisposed: true })
        {
            UseWaitCursor = true;
            advanced = new MainForm();
            UseWaitCursor = false;
        }
        advanced.Show();
        if (advanced.WindowState == FormWindowState.Minimized)
            advanced.WindowState = FormWindowState.Normal;
        advanced.Activate();
    }

    /// <summary>Fills small screens; on large ones leaves the desktop visible around it.</summary>
    private void PlaceOnScreen()
    {
        var free = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 728);
        StartPosition = FormStartPosition.CenterScreen;
        // Windows gives an app on a laptop with enlarged text a screen as small as 1093 x 614.
        MinimumSize = new Size(System.Math.Min(1024, free.Width), System.Math.Min(600, free.Height));
        Size = new Size(System.Math.Min(1560, free.Width), System.Math.Min(940, free.Height));
        if (free.Width <= 1600)
            WindowState = FormWindowState.Maximized;
    }
}
