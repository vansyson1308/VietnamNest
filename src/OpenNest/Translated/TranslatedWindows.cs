using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenNest.Localization;

namespace OpenNest.Translated
{
    /// <summary>
    /// Finishes each window before it is first seen in another language than it was designed in:
    /// lists show the names of their choices, and controls whose text outgrew them get room
    /// (<see cref="TextRoom"/>). The windows' own code and Designer files stay as they are.
    /// </summary>
    internal static class TranslatedWindows
    {
        private const int CbtHook = 5;
        private const int Activating = 5;

        private static readonly ConditionalWeakTable<Control, object> Prepared = new();
        private static readonly ConditionalWeakTable<Control, object> Waiting = new();
        private static readonly HookProcedure Procedure = OnWindowEvent;
        // A hook belongs to one thread and ends with it.
        [ThreadStatic]
        private static IntPtr hook;

        private delegate IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam);

        /// <summary>Watches the calling (UI) thread's windows. Windows reports one as it is about to be active.</summary>
        internal static void Watch()
        {
            if (hook == IntPtr.Zero)
                hook = SetWindowsHookEx(CbtHook, Procedure, IntPtr.Zero, GetCurrentThreadId());
        }

        /// <summary>Prepares <paramref name="root"/>, and what is added to it later. Does it once.</summary>
        internal static void Prepare(Control root)
        {
            if (!Prepared.TryAdd(root, root))
                return;
            Follow(root);
            TextRoom.Make(root);
        }

        private static IntPtr OnWindowEvent(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code == Activating)
            {
                try
                {
                    if (Control.FromHandle(wParam) is Form form)
                        Prepare(form);
                    else
                        MessageBoxButtons.Name(wParam);
                }
                catch (Exception ex)
                {
                    // An exception must not cross into Windows; the window only looks tighter.
                    Trace.TraceError($"Preparing a window failed: {ex}");
                }
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        private static void Follow(Control control)
        {
            if (control is ComboBox combo)
                ShowNames(combo);
            foreach (Control child in control.Controls)
                Follow(child);
            if (control is MdiClient)
                control.ControlAdded += (_, e) => PrepareOnLoad(e.Control);
            else
                control.ControlAdded += (_, e) => PrepareLater(control, e.Control);
            if (control is TabControl tabs)
                tabs.SelectedIndexChanged += (_, _) => MakeRoom(tabs.SelectedTab);
            if (control is DataGridView grid)
                grid.ColumnAdded += (_, _) => MakeRoomLater(grid);
            if (control is ToolStrip strip)
            {
                foreach (var box in strip.Items.OfType<ToolStripComboBox>())
                    ShowNames(box.ComboBox);
            }
        }

        private static void PrepareOnLoad(Control child)
        {
            if (child is Form { IsHandleCreated: false } form)
                form.Load += (_, _) => Prepare(form);
        }

        // Settings pages are rebuilt for each choice. Their rows are measured once, when all are in.
        private static void PrepareLater(Control parent, Control added)
        {
            Follow(added);
            MakeRoomLater(parent);
        }

        // A page that was never shown has no window of its own yet, but its form has.
        private static void MakeRoomLater(Control control)
        {
            var poster = control.IsHandleCreated ? control : control.FindForm();
            if (poster is not { IsHandleCreated: true } || !Waiting.TryAdd(control, control))
                return;
            poster.BeginInvoke(() =>
            {
                Waiting.Remove(control);
                MakeRoom(control);
            });
        }

        private static void MakeRoom(Control control)
        {
            if (control is { IsDisposed: false })
                TextRoom.Make(control);
        }

        /// <summary>
        /// Shows a list's choices by name while the code keeps reading the English item. A box the
        /// operator can type in keeps its items, because what it shows is what is stored.
        /// </summary>
        private static void ShowNames(ComboBox combo)
        {
            if (combo.DropDownStyle != ComboBoxStyle.DropDownList || combo.DisplayMember.Length > 0
                || !Prepared.TryAdd(combo, combo))
                return;
            combo.FormattingEnabled = true;
            combo.Format += (_, e) =>
            {
                // A window that names its items itself has done so by now.
                if (e.ListItem is string or Enum && Equals(e.Value?.ToString(), e.ListItem.ToString()))
                    e.Value = CutProfileName(Tr.Value(e.ListItem));
            };
        }

        // Cut profiles are stored by names such as "O2, 7.5 lens, 2.0 nozzle".
        private static string CutProfileName(string name) =>
            Regex.Replace(name, @"(?<=^|, )([^,]+?) (lens|nozzle)(?=,| \(|$)",
                match => (match.Groups[2].Value == "lens" ? "thấu kính " : "béc ") + match.Groups[1].Value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int kind, HookProcedure procedure, IntPtr module, uint thread);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
    }
}
