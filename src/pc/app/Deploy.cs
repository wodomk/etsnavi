// Wgrywanie ETSNavi na nawigacje: przez agenta (ceagent), przez ActiveSync/RAPI albo na dysk wymienny.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

class DeployOptions
{
    public string Method = "agent";     // agent | rapi | disk
    public string DeviceDir = "";        // np. \SDMMC\etsnavi albo F:\etsnavi
    public bool App = true, Map, Voice, Gfx;
    public string VoiceName;
}

static class Deploy
{
    static readonly string[] Candidates = { @"\SDMMC", @"\Storage Card", @"\SD Card", @"\SDMemory", @"\ResidentFlash", @"\NandFlash", @"\My Flash Disk" };

    static string CeTool { get { return Paths.InBin("cetool.exe"); } }
    static string Agent { get { return Paths.InBin("ce.exe"); } }

    static int Tool(string method, string args, Action<string, string> log)
    {
        return ProcRunner.Run(method == "rapi" ? CeTool : Agent, args, log, method == "rapi" ? "rapi" : "agent", 120000);
    }

    static string Q(string s) { return "\"" + s + "\""; }

    // szuka folderu na nawigacji: istniejacy ...\etsnavi albo pierwsza pamiec (karta SD, pamiec wewnetrzna)
    public static string DetectDir(string method, Action<string, string> log)
    {
        if (method == "disk")
        {
            foreach (var d in DriveInfo.GetDrives())
                if (d.DriveType == DriveType.Removable && d.IsReady) return d.Name + "etsnavi";
            return null;
        }
        var lines = new List<string>();
        string star = method == "rapi" ? "\\*" : "";      // cetool ls bierze wzorzec, agent: katalog
        int rc = ProcRunner.Run(method == "rapi" ? CeTool : Agent, "ls \\" + star, (n, l) => lines.Add(l), "ls", 30000);
        if (rc != 0) { foreach (string l in lines) log(method, l); return null; }
        string all = string.Join("\n", lines.ToArray());
        string first = null;
        foreach (string c in Candidates)
        {
            string name = c.TrimStart('\\');
            if (!Regex.IsMatch(all, @"(^|\s)" + Regex.Escape(name) + @"\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)) continue;
            if (first == null) first = c;
            var sub = new List<string>();
            ProcRunner.Run(method == "rapi" ? CeTool : Agent, "ls " + Q(c + star), (n, l) => sub.Add(l), "ls", 30000);
            foreach (string l in sub) if (Regex.IsMatch(l, @"(^|\s)etsnavi\s*$", RegexOptions.IgnoreCase)) return c + @"\" + Regex.Match(l, @"(?i)etsnavi").Value;
        }
        return first == null ? null : first + @"\etsnavi";
    }

    // zrzut ekranu nawigacji: agent wgrywa shot.req obok etsnavi.exe, aplikacja zapisuje shot.bmp, pobieramy go i zapisujemy jako PNG
    public static string Screenshot(string deviceDir, string outDir, Action<string, string> log)
    {
        string dir = deviceDir.TrimEnd('\\');
        string req = Path.Combine(Path.GetTempPath(), "etsnavi_shot.req");
        File.WriteAllText(req, "shot");
        Tool("agent", "rm " + Q(dir + @"\shot.bmp"), (a, b) => { });
        if (Tool("agent", "push " + Q(req) + " " + Q(dir + @"\shot.req"), (a, b) => { }) != 0) return null;
        string tmp = Path.Combine(Path.GetTempPath(), "etsnavi_shot.bmp");
        for (int i = 0; i < 20; i++)
        {
            System.Threading.Thread.Sleep(400);
            if (File.Exists(tmp)) File.Delete(tmp);
            if (Tool("agent", "pull " + Q(dir + @"\shot.bmp") + " " + Q(tmp), (a, b) => { }) == 0 && File.Exists(tmp) && new FileInfo(tmp).Length > 1000)
            {
                Directory.CreateDirectory(outDir);
                string png = Path.Combine(outDir, "nav_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                using (var b = new System.Drawing.Bitmap(tmp)) b.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                File.Delete(tmp);
                return png;
            }
        }
        return null;
    }

    public static bool Run(DeployOptions o, Action<string, string> log)
    {
        var files = new List<KeyValuePair<string, string>>();   // (plik na PC, sciezka wzgledna na nawigacji)
        Action<string, string> add = (local, rel) => files.Add(new KeyValuePair<string, string>(local, rel));
        if (o.App)
        {
            add(Paths.InBin(@"device\etsnavi.exe"), "etsnavi.exe");
            add(Paths.InBin(@"device\ceagent.exe"), "ceagent.exe");
            if (Directory.Exists(Paths.InBin(@"device\sounds")))     // sygnaly dzwiekowe zdarzen (ding.wav) obok nagran lektora
                foreach (string f in Directory.GetFiles(Paths.InBin(@"device\sounds"), "*.wav")) add(f, @"voice\" + Path.GetFileName(f));
            if (Directory.Exists(Paths.InBin(@"device\lang")))
                foreach (string f in Directory.GetFiles(Paths.InBin(@"device\lang"), "*.txt")) add(f, @"lang\" + Path.GetFileName(f));
        }
        if (o.Map) add(Paths.Data(@"map\europe.bin"), @"map\europe.bin");
        if (o.Voice && !string.IsNullOrEmpty(o.VoiceName))
            foreach (string f in Directory.GetFiles(Path.Combine(Paths.Voices, o.VoiceName), "*.wav")) add(f, @"voice\" + Path.GetFileName(f));
        if (o.Gfx && Directory.Exists(Paths.InBin(@"device\gfx")))
            foreach (string f in Directory.GetFiles(Paths.InBin(@"device\gfx"), "*.bmp")) add(f, @"gfx\" + Path.GetFileName(f));
        foreach (var f in files)
            if (!File.Exists(f.Key)) { log("wgrywanie", Lang.F("dep.missing", f.Key)); return false; }
        if (files.Count == 0) { log("wgrywanie", Lang.T("dep.nothing")); return false; }

        string dir = o.DeviceDir.TrimEnd('\\');
        log("wgrywanie", Lang.F("dep.start", files.Count, dir, o.Method));

        if (o.Method == "disk")
        {
            foreach (var f in files)
            {
                string dst = Path.Combine(dir, f.Value);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(f.Key, dst, true);
            }
            log("wgrywanie", Lang.T("dep.disk_done"));
            return true;
        }

        if (o.App && o.Method == "agent") Tool("agent", "kill etsnavi.exe", log);
        var made = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int n = 0, failed = 0;
        foreach (var f in files)
        {
            string remote = dir + @"\" + f.Value;
            string rdir = remote.Substring(0, remote.LastIndexOf('\\'));
            if (o.Method == "rapi" && made.Add(rdir)) Tool("rapi", "mkdir " + Q(rdir), (a, b) => { });
            int rc = Tool(o.Method, "push " + Q(f.Key) + " " + Q(remote), (a, b) => { });
            if (rc != 0)
            {
                // ceagent.exe jest zajety, gdy agent dziala: wtedy zostaje stara wersja
                if (f.Value == "ceagent.exe") log("wgrywanie", Lang.T("dep.agent_busy"));
                else { failed++; log("wgrywanie", Lang.F("dep.failed_file", f.Value)); }
            }
            if (++n % 20 == 0) log("wgrywanie", Lang.F("dep.progress", n, files.Count));
        }
        if (failed > 0) { log("wgrywanie", Lang.F("dep.failed", failed)); return false; }
        if (o.App) Tool(o.Method, "run " + Q(dir + @"\etsnavi.exe"), log);
        log("wgrywanie", Lang.T("dep.done"));
        return true;
    }
}
