// Sprawdzanie i naprawianie konfiguracji: wtyczka w ETS2, Node, router, mapa, glosy, ActiveSync, autostart.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

static class Checks
{
    // ---------------- ETS2 i wtyczka telemetrii ----------------
    public static List<string> GameDirs()
    {
        var res = new List<string>();
        var libs = new List<string>();
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                    ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
        if (steam != null)
        {
            steam = steam.Replace('/', '\\');
            libs.Add(steam);
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        foreach (string lib in libs)
        {
            string g = Path.Combine(lib, @"steamapps\common\Euro Truck Simulator 2");
            if (File.Exists(Path.Combine(g, @"bin\win_x64\eurotrucks2.exe")) && !res.Exists(x => string.Equals(x, g, StringComparison.OrdinalIgnoreCase)))
                res.Add(g);
        }
        return res;
    }

    static string PluginPath(string game) { return Path.Combine(game, @"bin\win_x64\plugins\scs-telemetry.dll"); }
    public static string PluginSource { get { return Paths.InBin(@"plugin\scs-telemetry.dll"); } }

    public static bool PluginInstalled(string game) { return File.Exists(PluginPath(game)); }

    public static bool InstallPlugin(string game, out string msg)
    {
        string dst = PluginPath(game);
        if (!File.Exists(PluginSource)) { msg = Lang.F("wiz.game.no_source", PluginSource); return false; }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(PluginSource, dst, true);
            msg = Lang.F("wiz.game.installed", dst);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // gra w Program Files: kopiujemy z uprawnieniami administratora
            bool ok = ProcRunner.RunElevated("cmd.exe", "/c mkdir \"" + Path.GetDirectoryName(dst) + "\" 2>nul & copy /y \"" + PluginSource + "\" \"" + dst + "\"");
            msg = ok && File.Exists(dst) ? Lang.F("wiz.game.installed_admin", dst) : Lang.F("wiz.game.copy_fail", dst);
            return ok && File.Exists(dst);
        }
        catch (Exception e) { msg = Lang.F("log.error", e.Message); return false; }
    }

    // ---------------- router, mapa, glosy ----------------
    public static string NodeVersion()
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo("node", "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            string v = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(5000);
            return v.StartsWith("v") ? v : null;
        }
        catch { return null; }
    }

    public static string GitVersion()
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo("git", "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            string v = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(5000);
            return v.StartsWith("git version") ? "Git " + v.Substring(12) : null;
        }
        catch { return null; }
    }

    // po instalacji programu (winget) PATH w naszym procesie jest stary: bierzemy aktualny z rejestru
    public static void RefreshPath()
    {
        string m = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine) ?? "";
        string u = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
        Environment.SetEnvironmentVariable("Path", m + ";" + u);
    }

    public static bool RouterInstalled
    {
        get
        {
            string m = Path.Combine(Paths.Root, @"third_party\maps");
            return Directory.Exists(Path.Combine(m, "node_modules")) && File.Exists(Path.Combine(m, @"packages\clis\etsnavi-router\index.ts"));
        }
    }

    public static bool MapReady { get { return File.Exists(Paths.Data(@"map\europe.bin")); } }
    public static bool GraphReady { get { return File.Exists(Paths.Data(@"parsed\europe-graph.json")) && File.Exists(Paths.Data(@"parsed\europe-roundabouts.json")); } }
    public static bool DeviceBuilt { get { return File.Exists(Paths.InBin(@"device\etsnavi.exe")); } }

    // ---------------- ActiveSync / Windows Mobile Device Center ----------------
    const string CeKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows CE Services";

    public static bool WmdcInstalled
    {
        get { return File.Exists(Environment.ExpandEnvironmentVariables(@"%WINDIR%\WindowsMobile\wmdc.exe")) || Registry.GetValue(CeKey, "InstalledDir", null) != null; }
    }

    // dluzszy czas na odpowiedz urzadzenia + tryb goscia: bez tego czesc nawigacji (np. Lark) rozlacza sie po kilku sekundach
    public static bool WmdcTuned
    {
        get
        {
            object t = Registry.GetValue(CeKey, "WaitV2TimeoutSeconds", null), g = Registry.GetValue(CeKey, "GuestOnly", null);
            return t is int && (int)t >= 30 && g is int && (int)g == 1;
        }
    }

    public static bool TuneWmdc()
    {
        string k = @"HKLM\SOFTWARE\Microsoft\Windows CE Services";
        // + znana poprawka WMDC na Windows 10/11: uslugi RapiMgr i WcesComm we wlasnym procesie jako konto systemowe
        string svc = "";
        foreach (string n in new[] { "RapiMgr", "WcesComm" })
            svc += " & reg add HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + n + " /v SvcHostSplitDisable /t REG_DWORD /d 1 /f" +
                   " & sc config " + n + " obj= LocalSystem type= own start= auto & net start " + n;
        ProcRunner.RunElevated("cmd.exe", "/c reg add \"" + k + "\" /v WaitV2TimeoutSeconds /t REG_DWORD /d 30 /f && reg add \"" + k + "\" /v GuestOnly /t REG_DWORD /d 1 /f" + svc);
        return WmdcTuned;     // "net start" konczy sie bledem, gdy usluga juz dziala: liczy sie stan rejestru
    }

    // ---------------- autostart z Windows ----------------
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool AutostartEnabled
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("ETSNavi") != null; }
    }

    public static void SetAutostart(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue("ETSNavi", "\"" + Paths.InBin("ETSNavi.exe") + "\" --tray");
            else if (k.GetValue("ETSNavi") != null) k.DeleteValue("ETSNavi");
        }
    }
}
