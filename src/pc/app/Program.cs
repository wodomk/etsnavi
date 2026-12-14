// ETSNavi na PC: jeden program do uruchamiania serwera, wgrywania na nawigacje i konfiguracji.
//   ETSNavi.exe          - okno
//   ETSNavi.exe --tray   - start schowany w zasobniku (autostart z Windows)
using System;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    public const string Version = "1.0";
    public static bool RestartRequested;

    [STAThread]
    static void Main(string[] args)
    {
        int li = Array.IndexOf(args, "--lang");
        Lang.Load(Paths.InBin("lang"), li >= 0 && li + 1 < args.Length ? args[li + 1] : new Settings().Language);
        int si = Array.IndexOf(args, "--screenshot");
        if (si >= 0 && si + 1 < args.Length)
        {
            Application.EnableVisualStyles();
            var f = new MainForm(false, true);
            f.Shown += (s, e) =>
            {
                var t = new System.Windows.Forms.Timer { Interval = 1500 };
                t.Tick += (s2, e2) =>
                {
                    t.Stop();
                    f.SaveScreenshots(args[si + 1]);
                    var w = new SetupWizard(new Settings(), null);
                    w.Show(f); Application.DoEvents();
                    w.SaveShots(args[si + 1]);
                    w.Close(); f.Close();
                };
                t.Start();
            };
            Application.Run(f);
            return;
        }
        bool created;
        using (var mutex = new Mutex(true, "ETSNavi-PC", out created))
        {
            if (!created)
            {
                MessageBox.Show(Lang.T("app.already"), "ETSNavi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool tray = Array.IndexOf(args, "--tray") >= 0;
            Application.Run(new MainForm(tray || new Settings().StartInTray));
        }
        // zmiana jezyka: nowy proces po zwolnieniu blokady pojedynczej instancji
        if (RestartRequested) System.Diagnostics.Process.Start(Application.ExecutablePath);
    }
}
