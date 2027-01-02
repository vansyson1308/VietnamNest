using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenNest.Translated
{
    /// <summary>
    /// Names the buttons of Windows' own message boxes in Vietnamese. Windows names them in its display
    /// language, which is English on many PCs here, under a question asked in Vietnamese.
    /// </summary>
    internal static class MessageBoxButtons
    {
        // Every message box shows its text in a control with this number; file windows have none.
        private const int MessageText = 0xFFFF;

        private static readonly Dictionary<int, string> Names = new()
        {
            [1] = "OK",
            [2] = "&Hủy",
            [3] = "&Dừng",
            [4] = "&Thử lại",
            [5] = "&Bỏ qua",
            [6] = "&Có",
            [7] = "&Không",
            [10] = "&Thử lại",
            [11] = "T&iếp tục",
        };

        /// <summary>Does nothing when <paramref name="window"/> is no message box.</summary>
        internal static void Name(IntPtr window)
        {
            var kind = new StringBuilder(16);
            if (GetClassName(window, kind, kind.Capacity) == 0 || kind.ToString() != "#32770"
                || GetDlgItem(window, MessageText) == IntPtr.Zero)
                return;
            // A box with only OK calls that button Cancel, so that Esc closes it.
            var hasOneButton = true;
            foreach (var number in Names.Keys)
                hasOneButton &= number == 2 || GetDlgItem(window, number) == IntPtr.Zero;
            foreach (var (number, name) in Names)
            {
                if (GetDlgItem(window, number) is var button && button != IntPtr.Zero)
                    SetWindowText(button, hasOneButton ? "OK" : name);
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDlgItem(IntPtr dialog, int number);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder text, int length);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowText(IntPtr window, string text);
    }
}
