using System;
using System.Windows.Forms;
using OpenNest.Product;
using Velopack;

namespace OpenNest
{
    internal static class MainApp
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Must run before anything else: on first launch after an update,
            // Velopack re-invokes the new exe with hidden hook arguments and
            // this call handles them and exits, so the UI below never runs.
            VelopackApp.Build().Run();

            ProductLanguage.Apply();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (AppStart.CreateWindow(args) is { } window)
                Application.Run(window);
        }
    }
}
