using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using OpenNest.Localization;
using OpenNest.Product;
using OpenNest.Translated;

namespace OpenNest.WinForms.Tests.Screens;

/// <summary>
/// With <see cref="Variable"/> naming a folder, keeps a picture and the problems of every window
/// the tests close, as the test left it. Run the whole suite in Vietnamese that way to see nearly
/// every window with something in it; its English assertions then fail, which does not matter.
/// </summary>
internal static class ScreenWatch
{
    public const string Variable = "OPENNEST_SCREENS";

    private const int CbtHook = 5;
    private const int Closing = 4;
    private const int PicturesPerWindow = 4;

    private static readonly string? Folder = Environment.GetEnvironmentVariable(Variable);
    private static readonly Dictionary<string, HashSet<string>> Kept = new();
    private static readonly HashSet<string> Reported = new();
    private static readonly HookProcedure Procedure = OnWindowEvent;

    [ThreadStatic]
    private static IntPtr hook;

    private delegate IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam);

    /// <summary>Call on each UI thread before it creates a window.</summary>
    public static void Attach()
    {
        if (Environment.GetEnvironmentVariable(ProductLanguage.Variable) == null)
            return;
        ProductLanguage.Apply();
        if (!string.IsNullOrEmpty(Folder) && hook == IntPtr.Zero)
            hook = SetWindowsHookEx(CbtHook, Procedure, IntPtr.Zero, GetCurrentThreadId());
    }

    /// <summary>Saves the window's picture and problems under its type's name.</summary>
    public static void Keep(Form form, string? part = null)
    {
        if (string.IsNullOrEmpty(Folder) || form.Width < 20 || form.Height < 20)
            return;
        var name = form.GetType().Name + (part == null ? "" : "-" + part);
        var texts = string.Join('|', ScreenAudit.Self(form).SelectMany(ScreenAudit.Texts));
        var look = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes($"{form.Size}{texts}")));
        lock (Kept)
        {
            Directory.CreateDirectory(Folder);
            var problems = ScreenAudit.Problems(form).Select(problem => $"{name}: {problem}").Where(Reported.Add);
            File.AppendAllLines(Path.Combine(Folder, "problems.txt"), problems);
            if (!Kept.TryGetValue(name, out var looks))
                Kept[name] = looks = new HashSet<string>();
            if (looks.Count >= PicturesPerWindow || !looks.Add(look))
                return;
            using var picture = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(picture, new Rectangle(System.Drawing.Point.Empty, form.Size));
            picture.Save(Path.Combine(Folder, $"{name}-{looks.Count}.png"), ImageFormat.Png);
        }
    }

    private static IntPtr OnWindowEvent(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code == Closing && Control.FromHandle(wParam) is Form form)
        {
            try
            {
                Keep(form);
            }
            catch (Exception ex)
            {
                // The window may be half gone already; the next one of its kind may not be.
                Console.WriteLine($"{form.GetType().Name} was not kept: {ex.Message}");
            }
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int kind, HookProcedure procedure, IntPtr module, uint thread);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
