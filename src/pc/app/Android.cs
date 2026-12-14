// Tablet z Androidem (src/android): wykrywanie, wgrywanie i zrzut ekranu przez adb, zamiast agenta i ActiveSync.
// Dane leza na tablecie w /sdcard/etsnavi (map, voice), aplikacja to com.etsnavi.app.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

static class AndroidDevice
{
    public const string Dir = "/sdcard/etsnavi", Package = "com.etsnavi.app";

    public static string Adb
    {
        get
        {
            foreach (string v in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
            {
                string d = Environment.GetEnvironmentVariable(v);
                if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, @"platform-tools\adb.exe"))) return Path.Combine(d, @"platform-tools\adb.exe");
            }
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk\platform-tools\adb.exe");
            if (File.Exists(local)) return local;
            string bin = Paths.InBin(@"platform-tools\adb.exe");
            if (File.Exists(bin)) return bin;
            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try { if (p.Length > 0 && File.Exists(Path.Combine(p, "adb.exe"))) return Path.Combine(p, "adb.exe"); } catch { }
            return null;
        }
    }

    // APK: bin\android\etsnavi.apk (paczka, build.ps1) albo swiezo zbudowany w src\android
    public static string Apk
    {
        get
        {
            string a = Paths.InBin(@"android\etsnavi.apk");
            if (File.Exists(a)) return a;
            return Path.Combine(Paths.Root, @"src\android\app\build\outputs\apk\debug\app-debug.apk");
        }
    }

    static int Run(string args, out string output, int timeoutMs = 600000)
    {
        output = "";
        string adb = Adb;
        if (adb == null) { output = Lang.T("dev.android_noadb"); return -1; }
        var psi = new ProcessStartInfo(adb, args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false),
        };
        try
        {
            using (var p = Process.Start(psi))
            {
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } output = o; return -1; }
                output = (o + err.Result).Trim();
                return p.ExitCode;
            }
        }
        catch (Exception e) { output = e.Message; return -1; }
    }

    static string Q(string s) { return "\"" + s + "\""; }

    /// <summary>nazwa tabletu (producent i model) albo null; powod braku idzie do dziennika</summary>
    public static string Detect(Action<string, string> log)
    {
        if (Adb == null) { log("wgrywanie", Lang.T("dev.android_noadb")); return null; }
        string o;
        Run("devices", out o, 20000);
        if (Regex.IsMatch(o, @"\tunauthorized")) { log("wgrywanie", Lang.T("dev.android_unauth")); return null; }
        if (!Regex.IsMatch(o, @"\tdevice\b")) { log("wgrywanie", Lang.T("dev.android_none")); return null; }
        string man, model, rel;
        Run("shell getprop ro.product.manufacturer", out man, 20000);
        Run("shell getprop ro.product.model", out model, 20000);
        Run("shell getprop ro.build.version.release", out rel, 20000);
        return (man + " " + model).Trim() + ", Android " + rel;
    }

    public static bool Deploy(DeployOptions o, Action<string, string> log)
    {
        string name = Detect(log);
        if (name == null) return false;
        log("wgrywanie", Lang.F("dev.android_found", name));

        var files = new List<KeyValuePair<string, string>>();
        if (o.App && Directory.Exists(Paths.InBin(@"device\sounds")))     // ding.wav obok nagran lektora
            foreach (string f in Directory.GetFiles(Paths.InBin(@"device\sounds"), "*.wav")) files.Add(new KeyValuePair<string, string>(f, "voice/" + Path.GetFileName(f)));
        if (o.Map) files.Add(new KeyValuePair<string, string>(Paths.Data(@"map\europe.bin"), "map/europe.bin"));
        string voiceDir = o.Voice && !string.IsNullOrEmpty(o.VoiceName) ? Path.Combine(Paths.Voices, o.VoiceName) : null;
        foreach (var f in files)
            if (!File.Exists(f.Key)) { log("wgrywanie", Lang.F("dep.missing", f.Key)); return false; }
        if (voiceDir != null && !Directory.Exists(voiceDir)) { log("wgrywanie", Lang.F("dep.missing", voiceDir)); return false; }
        if (!o.App && files.Count == 0 && voiceDir == null) { log("wgrywanie", Lang.T("dep.nothing")); return false; }

        string r;
        if (o.App)
        {
            string apk = Apk;
            if (!File.Exists(apk)) { log("wgrywanie", Lang.F("dev.android_noapk", apk)); return false; }
            log("wgrywanie", Lang.T("dev.android_install"));
            if (Run("install -r " + Q(apk), out r) != 0 || r.Contains("Failure")) { log("wgrywanie", r); log("wgrywanie", Lang.F("dep.failed_file", Path.GetFileName(apk))); return false; }
        }
        Run("shell mkdir -p " + Dir + "/map " + Dir + "/voice", out r, 30000);
        int count = files.Count + (voiceDir != null ? Directory.GetFiles(voiceDir, "*.wav").Length : 0);
        if (count > 0) log("wgrywanie", Lang.F("dep.start", count, Dir, "adb"));
        if (voiceDir != null)
        {
            Run("shell rm -f " + Dir + "/voice/*.wav", out r, 30000);       // inny glos: stare nagrania precz
            if (Run("push " + Q(voiceDir + @"\.") + " " + Dir + "/voice/", out r) != 0) { log("wgrywanie", r); log("wgrywanie", Lang.F("dep.failed_file", o.VoiceName)); return false; }
        }
        foreach (var f in files)
            if (Run("push " + Q(f.Key) + " " + Dir + "/" + f.Value, out r) != 0) { log("wgrywanie", r); log("wgrywanie", Lang.F("dep.failed_file", f.Value)); return false; }

        // uruchom (ponownie) aplikacje: po wgraniu mapy albo glosu musi je wczytac od nowa
        Run("shell am force-stop " + Package, out r, 30000);
        Run("shell am start -n " + Package + "/.MainActivity", out r, 30000);
        log("wgrywanie", Lang.T("dev.android_start"));
        log("wgrywanie", Lang.T("dep.done"));
        return true;
    }

    // zrzut ekranu: screencap na tablecie, pobranie, obrot wg orientacji ekranu, PNG w outDir
    public static string Screenshot(string outDir, Action<string, string> log)
    {
        if (Detect(log) == null) return null;
        string r, remote = "/sdcard/etsnavi_shot.png", tmp = Path.Combine(Path.GetTempPath(), "etsnavi_shot_android.png");
        if (Run("shell screencap -p " + remote, out r, 30000) != 0) { log("wgrywanie", r); return null; }
        if (File.Exists(tmp)) File.Delete(tmp);
        if (Run("pull " + remote + " " + Q(tmp), out r, 60000) != 0 || !File.Exists(tmp)) { log("wgrywanie", r); return null; }
        Run("shell rm " + remote, out r, 30000);
        // screencap zapisuje obraz w naturalnej orientacji panelu; SurfaceOrientation mowi, o ile ekran jest obrocony
        Run("shell dumpsys input", out r, 30000);
        Match m = Regex.Match(r, @"SurfaceOrientation:\s*(\d)");
        int rot = m.Success ? int.Parse(m.Groups[1].Value) : 0;
        Directory.CreateDirectory(outDir);
        string png = Path.Combine(outDir, "nav_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
        using (var src = new Bitmap(tmp))
        using (var b = new Bitmap(src))
        {
            if (rot == 1) b.RotateFlip(RotateFlipType.Rotate270FlipNone);
            else if (rot == 2) b.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (rot == 3) b.RotateFlip(RotateFlipType.Rotate90FlipNone);
            b.Save(png, System.Drawing.Imaging.ImageFormat.Png);
        }
        File.Delete(tmp);
        return png;
    }
}
