// Test tras bez gry: wyznacza trase routerem i przejezdza ja w symulacji przez te same klasy co serwer
// (RouteTracker, opis manewrow, lektor). Wynik: raport tekstowy, kontrole i karty manewrow z mapa.
//
// RouteTest.exe [--root <projekt>] [--out <katalog>] [--lang pl] [--voice automapa|tomtom] [pliki...]
//   plik .route   scenariusz (tests\routes): start, cel, oczekiwane manewry
//   plik .csv     zapis jazdy z serwera (bin\traces): przejazd po pozycjach z gry
// Bez plikow: wszystkie tests\routes\*.route.  Kod wyjscia: liczba nieudanych kontroli.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

class Expect { public string Type; public double X, Y, R; public int Line; }

class Scenario
{
    public string Name, File;
    public double StartX, StartZ, StartY, HeadingDeg;
    public string Comp = "", City = "", CityName = "", Dest = "";
    public double Scale = 18, Speed = 25;
    public List<Expect> Expects = new List<Expect>();
    public List<string[]> Trace;          // wiersze zapisu jazdy (gdy scenariusz z pliku .csv)
}

class StepLog
{
    public int Route, Index; public RouteStep S; public bool Skipped;
    public string Type, Text; public double At;
    public List<string> Voices = new List<string>();
    public List<string> Shown = new List<string>();
    public double LastShown = -1, MaxJump;
    public string Recorded = "";          // co pokazywal serwer w czasie jazdy (zapis .csv)
    public bool Reached;
}

static class RouteTest
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;
    static double simNow;
    static RouterClient router;
    static Catalog catalog;
    static MapTiles map;
    static string outRoot;
    static string voiceKind = "automapa";
    // odtwarzanie na nawigacji: serwer na porcie jak EtsServer, tempo czasu rzeczywistego razy liveSpeed
    static Server live;
    static double liveSpeed = 1;
    static double liveGameMin = 1440 + 600;     // wtorek 10:00

    static void LiveRoute(RouteData r)
    {
        var lines = new List<string> { "W|ets2", "L|" + Lang.Code, "R0" };
        var sb = new StringBuilder();
        for (int i = 0; i < r.X.Length; i++)
        {
            if (sb.Length == 0) sb.Append("R+|"); else sb.Append(';');
            sb.Append(r.X[i].ToString("0.0", ci)).Append(',').Append(r.Y[i].ToString("0.0", ci));
            if ((i + 1) % 1000 == 0) { lines.Add(sb.ToString()); sb.Length = 0; }
        }
        if (sb.Length > 0) lines.Add(sb.ToString());
        live.SetWelcome(lines);
        foreach (var l in lines) live.Broadcast(l);
    }

    static int Main(string[] args)
    {
        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        string lang = "pl";
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--root") root = args[++i];
            else if (args[i] == "--out") outRoot = args[++i];
            else if (args[i] == "--lang") lang = args[++i];
            else if (args[i] == "--voice") voiceKind = args[++i];
            else if (args[i] == "--live") live = new Server(47001, new List<string> { "W|ets2" });
            else if (args[i] == "--speed") liveSpeed = double.Parse(args[++i], ci);
            else files.Add(args[i]);
        }
        Console.OutputEncoding = new UTF8Encoding(false);
        Lang.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang"), lang);
        if (outRoot == null) outRoot = Path.Combine(root, "out\\routetest");
        if (files.Count == 0) files.AddRange(Directory.GetFiles(Path.Combine(root, "tests\\routes"), "*.route").OrderBy(f => f));
        if (files.Count == 0) { Console.WriteLine("No scenarios."); return 1; }

        string parsed = Path.Combine(root, "data\\parsed");
        catalog = new Catalog(parsed);
        var cat = catalog; RouteTracker.LeftHandAt = (x, y) => cat.LeftHand(x, y);
        map = new MapTiles(Path.Combine(root, "data\\map\\europe.bin"));
        AnnounceClock.Source = () => simNow;

        Console.WriteLine("Starting router...");
        router = new RouterClient(Path.Combine(root, "third_party\\maps"), parsed);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!router.Ready && sw.Elapsed.TotalSeconds < 120) Thread.Sleep(200);
        if (!router.Ready) { Console.WriteLine("Router did not start."); router.Kill(); return 1; }

        int failed = 0;
        var summary = new StringBuilder();
        try
        {
            foreach (string f in files)
            {
                Scenario sc = f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? LoadTrace(f) : LoadScenario(f);
                int fl = Run(sc, summary);
                failed += fl;
            }
        }
        finally { router.Kill(); }
        Directory.CreateDirectory(outRoot);
        File.WriteAllText(Path.Combine(outRoot, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        Console.WriteLine();
        Console.Write(summary.ToString());
        Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " CHECK(S) FAILED");
        return failed;
    }

    // ---------- scenariusze ----------

    static Scenario LoadScenario(string file)
    {
        var sc = new Scenario { File = file, Name = Path.GetFileNameWithoutExtension(file) };
        int ln = 0;
        foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
        {
            ln++;
            string l = raw; int h = l.IndexOf('#'); if (h >= 0) l = l.Substring(0, h);
            var p = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;
            switch (p[0])
            {
                case "start":     // x z kurs_w_stopniach (zgodnie z zegarem od polnocy)
                    sc.StartX = D(p[1]); sc.StartZ = D(p[2]); sc.HeadingDeg = p.Length > 3 ? D(p[3]) : 0; break;
                case "dest":      // firma miasto [nazwa miasta]
                    sc.Comp = p[1] == "-" ? "" : p[1]; sc.City = p[2]; sc.CityName = p.Length > 3 ? string.Join(" ", p.Skip(3).ToArray()) : "";
                    sc.Dest = sc.City + (sc.Comp.Length > 0 ? ", " + sc.Comp : ""); break;
                case "scale": sc.Scale = D(p[1]); break;
                case "speed": sc.Speed = D(p[1]) / 3.6; break;
                case "expect":    // typ x y [promien]   (x, y jak na mapie nawigacji: y = -z); typ "none" = brak manewru
                    sc.Expects.Add(new Expect { Type = p[1], X = D(p[2]), Y = D(p[3]), R = p.Length > 4 ? D(p[4]) : 300, Line = ln }); break;
                case "trace": var t = LoadTrace(Path.Combine(Path.GetDirectoryName(file), p[1])); sc.Trace = t.Trace; sc.StartX = t.StartX; sc.StartY = t.StartY; sc.StartZ = t.StartZ; sc.HeadingDeg = t.HeadingDeg;
                    if (sc.City.Length == 0) { sc.Comp = t.Comp; sc.City = t.City; sc.CityName = t.CityName; sc.Dest = t.Dest; } break;
            }
        }
        return sc;
    }

    static Scenario LoadTrace(string file)
    {
        var sc = new Scenario { File = file, Name = Path.GetFileNameWithoutExtension(file), Trace = new List<string[]>() };
        foreach (string l in File.ReadAllLines(file, Encoding.UTF8))
        {
            if (l.StartsWith("# dest;"))
            {
                var p = l.Split(';'); var k = p[1].Split('|');
                sc.Comp = k[0]; sc.City = k.Length > 1 ? k[1] : ""; sc.CityName = k.Length > 2 ? k[2] : ""; sc.Dest = p.Length > 2 ? p[2] : sc.City;
                continue;
            }
            if (l.StartsWith("#") || l.Trim().Length == 0) continue;
            sc.Trace.Add(l.Split(';'));
        }
        // luki dluzsze niz 1,5 s (np. pozycje co 10 s z dziennika): punkty posrednie co sekunde
        var full = new List<string[]>();
        for (int i = 0; i < sc.Trace.Count; i++)
        {
            var a = sc.Trace[i];
            full.Add(a);
            if (i + 1 >= sc.Trace.Count) break;
            var b = sc.Trace[i + 1];
            double ta = D(a[0]), tb = D(b[0]);
            int steps = (int)Math.Floor(tb - ta);
            if (tb - ta <= 1.5 || tb - ta > 120) continue;
            for (int k = 1; k < steps; k++)
            {
                double f = k / (tb - ta);
                var m = (string[])a.Clone();
                foreach (int c in new[] { 0, 1, 2, 3, 5 }) m[c] = (D(a[c]) + (D(b[c]) - D(a[c])) * f).ToString("0.0", ci);
                full.Add(m);
            }
        }
        sc.Trace = full;
        if (sc.Trace.Count > 0)
        {
            var r = sc.Trace[0];
            sc.StartX = D(r[1]); sc.StartY = D(r[2]); sc.StartZ = D(r[3]); sc.HeadingDeg = (1 - D(r[4])) * 360;
        }
        return sc;
    }

    static double D(string s) { return double.Parse(s, ci); }

    static RouteData RequestRoute(Scenario sc, double x, double y, double z, double headingDeg)
    {
        RouteData got = null; string err = null; var done = new ManualResetEvent(false);
        double raw = 1 - (((headingDeg % 360) + 360) % 360) / 360.0;
        router.Request(x, y, z, raw, sc.Comp, sc.City, sc.CityName, (r, e) => { got = r; err = e; done.Set(); });
        if (!done.WaitOne(60000)) err = "timeout";
        if (got == null) Console.WriteLine("  no route: " + err);
        return got;
    }

    // ---------- przejazd ----------

    static int Run(Scenario sc, StringBuilder summary)
    {
        Console.WriteLine();
        Console.WriteLine("=== " + sc.Name + " (" + sc.Dest + ")");
        string dir = Path.Combine(outRoot, sc.Name);
        if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        Directory.CreateDirectory(dir);
        var rep = new StringBuilder();
        var timeline = new StringBuilder();
        var checks = new List<string>();
        int fails = 0;

        simNow = 1000;
        IAnnouncer ann = voiceKind == "tomtom" ? (IAnnouncer)new TomTomAnnouncer() : new AutomapaAnnouncer();
        ann.Reset();
        var route = RequestRoute(sc, sc.StartX, sc.StartY, sc.StartZ, sc.HeadingDeg);
        if (route == null) { summary.AppendLine("FAIL  " + sc.Name + ": no route"); return 1; }
        int routeNo = 1;
        var logs = new List<StepLog>();
        Action<RouteData> addRoute = r =>
        {
            Routes.Add(r);
            for (int i = 0; i < r.Steps.Count; i++)
            {
                var s = r.Steps[i]; string ty, tx; RouteTracker.Describe(s, out ty, out tx);
                logs.Add(new StepLog { Route = routeNo, Index = i, S = s, Skipped = IsSkipped(s), Type = ty, Text = tx, At = s.At });
            }
        };
        addRoute(route);
        var tracker = new RouteTracker(route);
        if (live != null)
        {
            Console.WriteLine("Waiting for the navigation device...");
            for (int w = 0; w < 600 && live.Count == 0; w++) Thread.Sleep(100);
            LiveRoute(route);
        }
        double liveLast = simNow;
        double scale = sc.Scale;
        ann.Scale = scale;
        string lastShown = null;
        double v = 0;
        int ticks = 0;
        int ti = 0;
        double t0 = sc.Trace != null && sc.Trace.Count > 0 ? D(sc.Trace[0][0]) : 0;
        double lastReroute = -100;

        while (true)
        {
            double x, y, z, kmh, heading; string recType = null, recText = null; double navDist = 0;
            if (sc.Trace != null)
            {
                if (ti >= sc.Trace.Count) break;
                var r = sc.Trace[ti++];
                simNow = 1000 + D(r[0]) - t0;
                x = D(r[1]); z = D(r[3]); y = -z; kmh = D(r[5]); heading = (1 - D(r[4])) * 360;
                navDist = D(r[6]);
                if (r.Length > 8) scale = Math.Max(1, D(r[8]));
                if (r.Length > 10) { recType = r[9]; recText = r[10]; }
                v = kmh / 3.6;
            }
            else
            {
                if (tracker.Along >= route.Total - 1) break;
                double dn2; RouteStep turn = NextSlow(tracker, out dn2);
                double target = sc.Speed;
                if (turn != null) target = Math.Min(target, Math.Sqrt(Sq(SlowSpeed(turn)) + 2 * 0.8 * Math.Max(0, dn2 - 15)));
                v = v < target ? Math.Min(target, v + 1.2 * 0.5) : target;
                double along = Math.Min(route.Total, tracker.Along + Math.Max(v, 2) * 0.5);
                PointAt(route, along, out x, out y, out heading);
                z = -y; kmh = v * 3.6;
                simNow += 0.5;
            }
            ticks++;
            tracker.Update(x, y, simNow);
            if (sc.Trace != null && tracker.OffRoute(simNow) && kmh > 3 && simNow - lastReroute > 8)
            {
                lastReroute = simNow;
                timeline.AppendLine(string.Format(ci, "{0,7:0.0} km  OFF ROUTE {1:0} m, new route", tracker.Along / 1000, tracker.OffDist));
                var nr = RequestRoute(sc, x, sc.Trace[ti - 1].Length > 2 ? D(sc.Trace[ti - 1][2]) : 0, z, heading);
                if (nr != null) { route = nr; routeNo++; addRoute(route); tracker = new RouteTracker(route); tracker.Update(x, y, simNow); if (live != null) LiveRoute(route); }
            }
            ann.Scale = scale;
            double dn; RouteStep step = tracker.NextStep(out dn);
            StepLog cur = step == null ? null : logs.LastOrDefault(l => l.S == step);
            foreach (var l in logs) if (l.Route == routeNo && !l.Reached && l.At <= tracker.Along + 3) l.Reached = true;

            string type = step == null ? "F" : cur.Type, text = step == null ? Lang.T("man.finish") : cur.Text;
            double game = dn * scale;
            string shown = type != "F" && game > 10000 ? "S " + Lang.T("man.straight") : type + " " + text;   // nawigacja: "Prosto" do 10 km przed manewrem
            if (shown != lastShown)
            {
                timeline.AppendLine(string.Format(ci, "{0,7:0.0} km  SHOW  {1,-40}  {2}", tracker.Along / 1000, shown, FmtDist(game)));
                lastShown = shown;
            }
            if (cur != null)
            {
                if (!cur.Shown.Contains(shown)) cur.Shown.Add(shown);
                if (cur.LastShown >= 0 && game - cur.LastShown > cur.MaxJump) cur.MaxJump = game - cur.LastShown;
                cur.LastShown = game;
                if (recType != null && recText != null && cur.Recorded.Length == 0 && game < 3000) cur.Recorded = recType + " " + recText;
            }
            var words = ann.Next(tracker, v);
            if (words != null && words.Count > 0)
            {
                string w = string.Join(" ", words.ToArray());
                timeline.AppendLine(string.Format(ci, "{0,7:0.0} km  VOICE {1,-40}  {2} before", tracker.Along / 1000, w, FmtDist(game)));
                var vs = tracker.Upcoming(1);
                var target = vs.Count > 0 ? logs.LastOrDefault(l => l.S == vs[0].Key) : null;
                if (target != null) target.Voices.Add(w + " @" + FmtDist(vs[0].Value * scale));
            }
            if (live != null)
            {
                double rem = Math.Max(0, route.Total - tracker.Along);
                live.Broadcast(string.Join("|", new[] { "T", kmh.ToString("0.0", ci), "0", "6", "1200", "300", "600",
                    x.ToString("0.0", ci), y.ToString("0.0", ci), (((heading % 360) + 360) % 360).ToString("0.0", ci),
                    (rem * scale).ToString("0", ci), (rem / Math.Max(v, 5) * 19).ToString("0", ci),
                    (step == null ? rem : dn).ToString("0", ci), type, text, sc.Dest, tracker.Segment.ToString(ci),
                    ((int)(liveGameMin + (simNow - 1000) * 19 / 60)).ToString(ci), step == null ? "" : step.Lanes, scale.ToString("0.00", ci) }));
                if (words != null && words.Count > 0) live.Broadcast("V|" + string.Join(".", words.ToArray()));
                int ms = (int)((simNow - liveLast) * 1000 / liveSpeed);
                liveLast = simNow;
                if (ms > 0) Thread.Sleep(Math.Min(ms, 3000));
            }
            if (ticks > 200000) break;
        }

        // ---------- kontrole ----------
        var shownSteps = logs.Where(l => !l.Skipped && l.S.Dir != -2).ToList();
        StepLog prev = null;
        foreach (var l in shownSteps)
        {
            if (l.Route != routeNo && !l.Reached) { prev = l; continue; }      // trasa zastapiona nowa przed tym manewrem
            if (l.Reached && l.Voices.Count == 0 && l.S.Dir != -3 && l.S.Dir != -4)      // prom: brak nagrania
            {
                bool chained = prev != null && prev.Voices.Any(w => w.Contains("potem"));
                if (!chained) checks.Add(Fail(ref fails, "no voice prompt for step " + Id(l) + " " + l.Type + " " + l.Text));
            }
            string vside = l.Voices.Count == 0 ? null : Side(l.Voices[0]);
            string sside = TypeSide(l.Type);
            if (vside != null && sside != null && vside != sside)
                checks.Add(Fail(ref fails, "screen says " + l.Type + " but voice says '" + l.Voices[0] + "' at step " + Id(l)));
            if (l.MaxJump > 300)
                checks.Add(Warn("distance to step " + Id(l) + " went up by " + FmtDist(l.MaxJump)));
            prev = l;
        }
        // dwa manewry w jednym miejscu (np. zawracanie rozbite na dwa "ostro w lewo") i zawracanie na trasie
        for (int i = 1; i < shownSteps.Count; i++)
        {
            var a = shownSteps[i - 1]; var b = shownSteps[i];
            if (a.Route != b.Route || b.S.Dir == -3) continue;
            if (b.At - a.At < 25)
                checks.Add(Fail(ref fails, string.Format(ci, "two manoeuvres {0:0} m apart: {1} {2} and {3} {4}", b.At - a.At, Id(a), a.Text, Id(b), b.Text)));
        }
        foreach (var l in shownSteps)
            if (l.S.Dir == 4 || l.S.Dir == 14 || Math.Abs(l.S.Angle) > 150)
                checks.Add(Fail(ref fails, "U-turn on the route at step " + Id(l) + " " + l.Text));
        foreach (var e in sc.Expects)
        {
            var near = shownSteps.Where(l => Dist(l.S.X, l.S.Y, e.X, e.Y) <= e.R).OrderBy(l => Dist(l.S.X, l.S.Y, e.X, e.Y)).FirstOrDefault();
            string where = string.Format(ci, "line {0}: {1} at {2:0},{3:0}", e.Line, e.Type, e.X, e.Y);
            if (e.Type == "none")
            {
                if (near != null) checks.Add(Fail(ref fails, where + ": got " + near.Type + " " + near.Text));
                else checks.Add("PASS  " + where);
            }
            else if (near == null) checks.Add(Fail(ref fails, where + ": no manoeuvre within " + e.R + " m"));
            else if (near.Type != e.Type) checks.Add(Fail(ref fails, where + ": got " + near.Type + " " + near.Text));
            else checks.Add("PASS  " + where);
        }

        // ---------- raport ----------
        rep.AppendLine("Scenario: " + sc.Name + "   destination: " + sc.Dest);
        rep.AppendLine(string.Format(ci, "Start: x {0:0} z {1:0} heading {2:0}   routes: {3}   length {4:0.0} km (map), ~{5:0} km (game, scale {6:0.0})",
            sc.StartX, sc.StartZ, sc.HeadingDeg, routeNo, Routes[Routes.Count - routeNo].Total / 1000, Routes[Routes.Count - routeNo].Total * scale / 1000, scale));
        rep.AppendLine();
        rep.AppendLine("Checks:");
        if (checks.Count == 0) rep.AppendLine("  (none)");
        foreach (var c in checks) rep.AppendLine("  " + c);
        rep.AppendLine();
        rep.AppendLine("Steps (x y = map position, for 'expect'):");
        foreach (var l in logs.Where(l => l.S.Dir != -2))
        {
            rep.AppendLine(string.Format(ci, "{0,-6} {1,6:0.0} km  {2,-5} {3,-32} dir {4,3} {5} angle {6,4:0} lanes [{7}]  at {8:0} {9:0}{10}",
                Id(l), l.At / 1000, l.Skipped ? "-" : l.Type, l.Skipped ? "(not shown)" : l.Text, l.S.Dir, l.S.Keep ? "keep" : "    ",
                l.S.Angle, l.S.Lanes, l.S.X, l.S.Y, l.Recorded.Length > 0 && l.Recorded != l.Type + " " + l.Text ? "   was: " + l.Recorded : ""));
            foreach (var w in l.Voices) rep.AppendLine("                voice: " + w);
        }
        rep.AppendLine();
        rep.AppendLine("Timeline:");
        rep.Append(timeline);
        File.WriteAllText(Path.Combine(dir, "report.txt"), rep.ToString(), new UTF8Encoding(false));

        // karty manewrow
        var cards = new List<string>();
        int n = 0;
        foreach (var l in shownSteps)
        {
            string file = Path.Combine(dir, string.Format("{0:000}_{1}.png", ++n, Id(l).Replace('/', '_')));
            DrawCard(file, l, logs, scale);
            cards.Add(file);
        }
        Sheet(cards, Path.Combine(dir, "_sheet.png"));

        foreach (var c in checks) Console.WriteLine("  " + c);
        summary.AppendLine((fails == 0 ? "PASS  " : "FAIL  ") + sc.Name + string.Format(ci, ": {0} manoeuvres, {1} failed check(s)  ({2})", shownSteps.Count, fails, dir));
        return fails;
    }

    static string Fail(ref int fails, string s) { fails++; return "FAIL  " + s; }
    static string Warn(string s) { return "WARN  " + s; }
    static string Id(StepLog l) { return l.Route + "/" + l.Index; }

    static bool IsSkipped(RouteStep s)
    {
        // ten sam warunek co RouteTracker.Skip (prywatny)
        return s.Dir == -2 || s.Dir == -1 || (s.Dir == 0 && s.StaySide == 0);
    }

    static string Side(string voice)
    {
        bool l = voice.Contains("lew") || voice.Contains("left"), r = voice.Contains("praw") || voice.Contains("right");
        if (voice.Contains("rondzie") || voice.Contains("ronda")) return null;
        return l && !r ? "L" : r && !l ? "R" : null;
    }

    static string TypeSide(string t)
    {
        if (t == "L" || t == "SL" || t == "KL") return "L";
        if (t == "R" || t == "SR" || t == "KR") return "R";
        return null;
    }

    static double SlowSpeed(RouteStep s)
    {
        if (s.Dir >= 21 && s.Dir <= 29) return 8;
        if (s.Dir == 4 || s.Dir == 14) return 4;
        if (s.Dir == 2 || s.Dir == 12 || s.Dir == 3 || s.Dir == 13) return 7;
        if (Math.Abs(s.Angle) > 40) return 12;
        return 20;
    }

    static RouteStep NextSlow(RouteTracker t, out double dist)
    {
        foreach (var kv in t.Upcoming(6)) if (SlowSpeed(kv.Key) < 20) { dist = kv.Value; return kv.Key; }
        dist = 0; return null;
    }

    static void PointAt(RouteData r, double s, out double x, out double y, out double heading)
    {
        int n = r.X.Length, lo = 0, hi = n - 1;
        s = Math.Max(0, Math.Min(r.Cum[n - 1], s));
        while (hi - lo > 1) { int m = (lo + hi) / 2; if (r.Cum[m] <= s) lo = m; else hi = m; }
        double f = (s - r.Cum[lo]) / Math.Max(1e-9, r.Cum[hi] - r.Cum[lo]);
        x = r.X[lo] + (r.X[hi] - r.X[lo]) * f; y = r.Y[lo] + (r.Y[hi] - r.Y[lo]) * f;
        heading = Math.Atan2(r.X[hi] - r.X[lo], r.Y[hi] - r.Y[lo]) * 180 / Math.PI;
    }

    static double Sq(double v) { return v * v; }
    static double Dist(double ax, double ay, double bx, double by) { return Math.Sqrt(Sq(ax - bx) + Sq(ay - by)); }
    static string FmtDist(double m) { return m >= 1000 ? (m / 1000).ToString("0.0", ci) + " km" : m.ToString("0", ci) + " m"; }

    // ---------- karty ----------

    static void DrawCard(string file, StepLog l, List<StepLog> logs, double scale)
    {
        const int W = 480, H = 300, Top = 56;
        var route = l.S;
        // trasa tej karty: punkty z RouteData, w ktorej jest krok (szukamy po obiekcie kroku)
        RouteData rd = null;
        foreach (var r in Routes) if (r.Steps.Contains(route)) rd = r;
        using (var bmp = new Bitmap(W, H))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(22, 36, 74));
            double cx = l.S.X, cy = l.S.Y, hd = 0, ex = 0, ey = 0;
            if (rd != null)
            {
                // srodek karty: miejsce manewru na trasie (rozejscie pasow), od ktorego liczona jest odleglosc
                double h0;
                PointAt(rd, l.S.At, out cx, out cy, out h0);
                double bx, by;
                PointAt(rd, l.S.At - 60, out bx, out by, out h0);
                hd = Math.Atan2(cx - bx, cy - by) * 180 / Math.PI;
                ex = rd.X[l.S.PointIndex]; ey = rd.Y[l.S.PointIndex];
            }
            float sc = 0.55f;   // piksele na metr
            var st = g.Save();
            g.TranslateTransform(W / 2, Top + (H - Top) * 0.62f);
            g.RotateTransform((float)-hd);
            map.Draw(g, cx, cy, 500, sc);
            if (rd != null)
            {
                var pts = new List<PointF>();
                for (int i = 0; i < rd.X.Length; i++)
                    if (Math.Abs(rd.Cum[i] - l.S.At) < 700)
                        pts.Add(new PointF((float)(rd.X[i] - cx) * sc, (float)-(rd.Y[i] - cy) * sc));
                if (pts.Count > 1) using (var pen = new Pen(Color.FromArgb(30, 80, 220), 7) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(pen, pts.ToArray());
                // wjazd na wezel (szara kropka)
                g.FillEllipse(Brushes.LightGray, (float)(ex - cx) * sc - 4, (float)-(ey - cy) * sc - 4, 8, 8);
            }
            // srodek wezla wg routera (czerwone kolko)
            float mx = (float)(l.S.X - cx) * sc, my = (float)-(l.S.Y - cy) * sc;
            using (var pen = new Pen(Color.FromArgb(240, 90, 90), 2)) g.DrawEllipse(pen, mx - 7, my - 7, 14, 14);
            g.FillEllipse(Brushes.White, -6, -6, 12, 12);
            g.FillEllipse(new SolidBrush(Color.FromArgb(233, 162, 59)), -4, -4, 8, 8);
            g.Restore(st);

            g.FillRectangle(new SolidBrush(Color.FromArgb(32, 58, 120)), 0, 0, W, Top);
            using (var f1 = new Font("Tahoma", 13, FontStyle.Bold))
            using (var f2 = new Font("Tahoma", 8.5f))
            {
                g.DrawString(l.Type + "   " + l.Text, f1, Brushes.White, 6, 4);
                string v = l.Voices.Count > 0 ? string.Join("  |  ", l.Voices.ToArray()) : "(no voice)";
                g.DrawString(v, f2, new SolidBrush(Color.FromArgb(150, 230, 150)), 7, 32);
                string info = string.Format(ci, "step {0}  dir {1} {2} angle {3:0}  lanes [{4}]  at {5:0} {6:0}  {7}", Id(l), l.S.Dir, l.S.Keep ? "keep" : "", l.S.Angle, l.S.Lanes, l.S.X, l.S.Y, l.S.HasFork ? string.Format(ci, "split {0:0} m after entry, others {1}", rd == null ? 0 : l.S.At - rd.Cum[l.S.PointIndex], l.S.ForkSide) : "no split data");
                g.FillRectangle(new SolidBrush(Color.FromArgb(160, 0, 0, 0)), 0, H - 18, W, 18);
                g.DrawString(info, f2, Brushes.Silver, 4, H - 16);
                if (l.Recorded.Length > 0 && l.Recorded != l.Type + " " + l.Text)
                    g.DrawString("was: " + l.Recorded, f2, Brushes.Orange, 4, H - 32);
            }
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    static readonly List<RouteData> Routes = new List<RouteData>();

    static void Sheet(List<string> cards, string file)
    {
        if (cards.Count == 0) return;
        int cols = 3, w = 480, h = 300, rows = (cards.Count + cols - 1) / cols;
        using (var bmp = new Bitmap(cols * w / 2, rows * h / 2))
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.White);
            for (int i = 0; i < cards.Count; i++)
                using (var im = Image.FromFile(cards[i])) g.DrawImage(im, (i % cols) * w / 2, (i / cols) * h / 2, w / 2 - 2, h / 2 - 2);
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}

// mapa z europe.bin (format: docs/dev/map-format.md), rysowana w ukladzie: piksel = (x - cx, -(y - cy)) * skala
class MapTiles
{
    readonly byte[] all;
    readonly int T, n;

    public MapTiles(string file)
    {
        all = File.Exists(file) ? File.ReadAllBytes(file) : null;
        if (all == null) return;
        T = BitConverter.ToUInt16(all, 6); n = BitConverter.ToInt32(all, 8);
    }

    public void Draw(Graphics g, double cx, double cy, double r, float sc)
    {
        if (all == null) return;
        Color[] col = { Color.Black, Color.FromArgb(233, 162, 59), Color.FromArgb(220, 200, 120), Color.FromArgb(150, 160, 185),
                        Color.FromArgb(70, 90, 130), Color.FromArgb(60, 120, 200), Color.FromArgb(85, 85, 95), Color.FromArgb(30, 46, 88) };
        float[] wid = { 1, 6, 5, 3, 2, 1, 1, 1 };
        int[] order = { 7, 4, 6, 5, 3, 2, 1 };
        foreach (int cls in order)
            for (int i = 0; i < n; i++)
            {
                int h = 12 + i * 12;
                int tx = BitConverter.ToInt16(all, h), ty = BitConverter.ToInt16(all, h + 2);
                if ((tx + 1) * T < cx - r - T || tx * T > cx + r + T || (ty + 1) * T < cy - r - T || ty * T > cy + r + T) continue;
                int p = (int)BitConverter.ToUInt32(all, h + 4);
                int nl = BitConverter.ToUInt16(all, p); p += 2;
                for (int k = 0; k < nl; k++)
                {
                    int c = all[p], fl = all[p + 1], np = BitConverter.ToUInt16(all, p + 2); p += 4;
                    if (c != cls || np < 2) { p += np * 4; continue; }
                    var pts = new PointF[np];
                    for (int j = 0; j < np; j++, p += 4)
                    {
                        double x = tx * T + BitConverter.ToInt16(all, p), y = ty * T + BitConverter.ToInt16(all, p + 2);
                        pts[j] = new PointF((float)(x - cx) * sc, (float)-(y - cy) * sc);
                    }
                    if (fl == 0) using (var pen = new Pen(col[c], wid[c])) g.DrawLines(pen, pts);
                    else if (np > 2) using (var b = new SolidBrush(fl == 2 ? Color.FromArgb(22, 36, 74) : col[c])) g.FillPolygon(b, pts);
                }
            }
    }
}
