using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenNest.Controls;

/// <summary>
/// A split container that can be laid out on a desktop nobody sees, such as the hidden one the help
/// captures run on. WinForms fills the splitter strip in the middle of laying out, which GDI+ can
/// refuse there. The error would leave both panels suspended and come up as a crash, for a strip that
/// is painted again anyway.
/// </summary>
internal sealed class SteadySplitContainer : SplitContainer
{
    private bool isLayoutCutShort;

    protected override void OnLayout(LayoutEventArgs e)
    {
        try
        {
            base.OnLayout(e);
        }
        catch (ExternalException)
        {
            // Both panels have their new bounds by now and wait to be resumed.
            isLayoutCutShort = true;
            Panel1.ResumeLayout();
            Panel2.ResumeLayout();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!isLayoutCutShort)
            return;
        // The splitter's own place was not updated; the window is on screen now.
        isLayoutCutShort = false;
        BeginInvoke(PerformLayout);
    }
}
