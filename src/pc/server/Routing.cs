// Routing dla serwera ETS2: proces etsnavi-router (Node) + sledzenie postepu na trasie.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public class RouteStep
{
    public int Dir;            // BranchType z truckermudgeon (patrz apis/navigation/constants.ts)
    public double X, Y;        // nawigacja: y = -z
    public string Text;
    public int Exit;
    public int PointIndex;
    public bool Keep;          // rozwidlenie / zjazd (maly kat): "trzymaj sie lewej/prawej"
    public double Angle;       // zmiana kierunku trasy w manewrze [stopnie], + = w prawo
    public bool TakeExit;      // rozwidlenie, na ktorym trasa schodzi pojedynczym pasem (zjazd): "zjedz w prawo/lewo"
    public int StaySide;       // jazda prosto obok zjazdu: -1 trzymaj sie lewej, +1 prawej (z pasow), 0 brak
    public double At;          // miejsce manewru na trasie [m od startu]: rozejscie pasow w wezle albo wjazd na wezel
    public string ForkSide = "";   // po ktorej stronie zostaja inne galezie w miejscu rozejscia: L, R, B (obie)
    public bool HasFork; public double ForkX, ForkY;
    // pasy dla nawigacji: pasy od lewej rozdzielone ',', w pasie kierunki rozdzielone '.', po ':' kierunek wlasciwy
    // np. "2:2,12:" = lewy pas w lewo (wlasciwy), prawy w prawo
    public string Lanes = "";
}

public class RouteData
{
    public double[] X, Y;      // punkty trasy (uklad nawigacji)
    public double[] Cum;       // dystans skumulowany [m]
    public List<RouteStep> Steps = new List<RouteStep>();
    public double Duration;
    public double Total { get { return Cum[Cum.Length - 1]; } }
}

public class RouterClient
{
    readonly Process proc;
    readonly StreamWriter stdin;
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    readonly object sync = new object();
    int nextId = 1;
    volatile bool ready;
    Action<RouteData, string> pending;
    int pendingId;

    public bool Ready { get { return ready; } }

    public RouterClient(string mapsDir, string dataDir)
    {
        var psi = new ProcessStartInfo("node", "--max-old-space-size=8192 --import tsx packages/clis/etsnavi-router/index.ts \"" + dataDir + "\"")
        {
            WorkingDirectory = mapsDir,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        proc = Process.Start(psi);
        stdin = new StreamWriter(proc.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        proc.ErrorDataReceived += (s, e) => { if (e.Data != null && e.Data.StartsWith("router") || e.Data != null && e.Data.StartsWith("trasa")) Server.Log("[router] " + e.Data); };
        proc.BeginErrorReadLine();
        var t = new Thread(ReadLoop) { IsBackground = true };
        t.Start();
    }

    void ReadLoop()
    {
        string line;
        while ((line = proc.StandardOutput.ReadLine()) != null)
        {
            if (!line.StartsWith("{")) continue;
            Dictionary<string, object> res;
            try { res = json.Deserialize<Dictionary<string, object>>(line); } catch { continue; }
            if (res.ContainsKey("ready")) { ready = true; Server.Log(Lang.T("srv.router_ready")); continue; }
            int id = Convert.ToInt32(res["id"]);
            Action<RouteData, string> cb;
            lock (sync) { if (id != pendingId) continue; cb = pending; pending = null; }
            if (cb == null) continue;
            if (!(bool)res["ok"]) { cb(null, res.ContainsKey("error") ? (string)res["error"] : "?"); continue; }
            cb(Parse(res), null);
        }
        Server.Log(Lang.T("srv.router_exit"));
    }

    static RouteData Parse(Dictionary<string, object> res)
    {
        var pts = (System.Collections.ArrayList)res["points"];
        var r = new RouteData();
        r.X = new double[pts.Count]; r.Y = new double[pts.Count]; r.Cum = new double[pts.Count];
        for (int i = 0; i < pts.Count; i++)
        {
            var p = (System.Collections.ArrayList)pts[i];
            r.X[i] = Convert.ToDouble(p[0]); r.Y[i] = -Convert.ToDouble(p[1]);
            if (i > 0) r.Cum[i] = r.Cum[i - 1] + Math.Sqrt(Sq(r.X[i] - r.X[i - 1]) + Sq(r.Y[i] - r.Y[i - 1]));
        }
        foreach (Dictionary<string, object> s in (System.Collections.ArrayList)res["steps"])
        {
            var lanes = new List<string>();
            var la = s.ContainsKey("lanes") ? s["lanes"] as System.Collections.ArrayList : null;
            if (la != null)
                foreach (Dictionary<string, object> l in la)
                {
                    var b = new List<string>();
                    foreach (object v in (System.Collections.ArrayList)l["b"]) b.Add(Convert.ToInt32(v).ToString(CultureInfo.InvariantCulture));
                    string act = l["a"] == null ? "" : Convert.ToInt32(l["a"]).ToString(CultureInfo.InvariantCulture);
                    lanes.Add(string.Join(".", b.ToArray()) + ":" + act);
                }
            r.Steps.Add(new RouteStep
            {
                Dir = Convert.ToInt32(s["dir"]),
                X = Convert.ToDouble(s["x"]),
                Y = -Convert.ToDouble(s["z"]),
                Text = (string)s["text"],
                Exit = Convert.ToInt32(s["exit"]),
                PointIndex = Math.Min(pts.Count - 1, Convert.ToInt32(s["pointIndex"])),
                Lanes = string.Join(",", lanes.ToArray()),
            });
            var fk = s.ContainsKey("fork") ? s["fork"] as Dictionary<string, object> : null;
            var st = r.Steps[r.Steps.Count - 1];
            st.At = r.Cum[st.PointIndex];
            if (fk != null)
            {
                st.HasFork = true; st.ForkX = Convert.ToDouble(fk["x"]); st.ForkY = -Convert.ToDouble(fk["z"]); st.ForkSide = (string)fk["side"];
                // na rondzie manewr zapowiada sie przy wjezdzie, nie przy zjezdzie z ronda
                if (!(st.Dir >= 21 && st.Dir <= 29)) st.At = ProjectAhead(r, st.PointIndex, st.ForkX, st.ForkY, st.At);
            }
        }
        r.Duration = Convert.ToDouble(res["duration"]);
        Classify(r);
        return r;
    }

    // miejsce na trasie najblizsze punktowi (x, y), szukane od punktu pi do 1,5 km dalej; gdy daleko od trasy: dotychczasowe
    static double ProjectAhead(RouteData r, int pi, double x, double y, double fallback)
    {
        double best = double.MaxValue, at = fallback;
        for (int i = Math.Max(0, pi - 3); i + 1 < r.X.Length && r.Cum[i] - r.Cum[pi] < 1500; i++)
        {
            double ax = r.X[i], ay = r.Y[i], dx = r.X[i + 1] - ax, dy = r.Y[i + 1] - ay, l2 = dx * dx + dy * dy;
            double t = l2 > 0 ? ((x - ax) * dx + (y - ay) * dy) / l2 : 0;
            if (t < 0) t = 0; else if (t > 1) t = 1;
            double d = Sq(ax + t * dx - x) + Sq(ay + t * dy - y);
            if (d < best) { best = d; at = r.Cum[i] + t * Math.Sqrt(l2); }
        }
        return best < 30 * 30 ? at : fallback;
    }

    // Rodzaj skretu z geometrii trasy (router liczy go z kata calej krzywej w prefabie, przez co
    // zjazdy i rozwidlenia na wezlach autostradowych wychodzily jako "skrec w lewo").
    static void Classify(RouteData r)
    {
        foreach (var s in r.Steps)
        {
            bool left = s.Dir >= 1 && s.Dir <= 3, right = s.Dir >= 11 && s.Dir <= 13;
            if (!left && !right) continue;
            // kat tuz przy miejscu rozejscia pasow (s.At; bez danych o wezle to wjazd na wezel): dalej droga moze juz skrecac
            double entry = r.Cum[s.PointIndex], at = Math.Max(entry, s.At);
            double hIn = Heading(r, at - 50, at), hOut = Heading(r, at, at + 40);
            double a = hOut - hIn;
            while (a > 180) a -= 360;
            while (a < -180) a += 360;
            s.Angle = a;
            double abs = Math.Abs(a);
            bool toRight = abs >= 12 ? a > 0 : right;            // przy malym kacie znak z routera
            // rozwidlenie: strona wynika z tego, gdzie zostaja inne galezie (inne po prawej = trzymaj sie lewej)
            if (abs < 25 && (s.ForkSide == "L" || s.ForkSide == "R")) toRight = s.ForkSide == "L";
            // pasy jada razem ponad 22 m za wjazdem na wezel: to rozwidlenie albo zjazd (na skrzyzowaniu rozchodza sie po 10-16 m),
            // nawet gdy galaz zaraz potem mocno skreca. Strona: przeciwna do pozostalych galezi.
            if (s.HasFork && at - entry > 22 && (s.ForkSide == "L" || s.ForkSide == "R") && abs < 135)
            {
                s.Keep = true; s.Dir = s.ForkSide == "L" ? 11 : 1;
                s.Lanes = SoftenLanes(s.Lanes);
                continue;
            }
            if (abs < 25) { s.Keep = true; s.Dir = toRight ? 11 : 1; }
            else if (abs < 50) s.Dir = toRight ? 11 : 1;
            else if (abs < 135) s.Dir = toRight ? 12 : 2;
            else s.Dir = toRight ? 13 : 3;
            if (s.Keep) s.Lanes = SoftenLanes(s.Lanes);
        }
        foreach (var s in r.Steps)
        {
            if (s.Keep)
            {
                // zjazdy sa po stronie ruchu (prawej, w UK lewej). Odbicie w druga strone to jazda dalej obok zjazdu: "trzymaj sie".
                // Odbicie w strone zjazdu jednym pasem (albo bez danych o pasach) to zjazd; kilkoma pasami to rozjazd autostrad.
                bool left = RouteTracker.LeftHandAt != null && RouteTracker.LeftHandAt(s.X, s.Y);
                int exitDir = left ? 1 : 11;
                s.TakeExit = s.Dir == exitDir && RouteTracker.ActiveLanes(s.Lanes) < 2;
            }
            if (s.Dir == 0) s.StaySide = RouteTracker.LaneSide(s.Lanes);          // prosto, a obok odchodzi zjazd: trzymaj sie strony przeciwnej
        }
        // po zjezdzie kolejne rozwidlenia na lacznicy (do 400 m) to juz "trzymaj sie", nie kolejne "zjedz"
        RouteStep lastExit = null;
        foreach (var s in r.Steps)
        {
            if (!s.TakeExit) continue;
            if (lastExit != null && s.At - lastExit.At < 400) s.TakeExit = false;
            else lastExit = s;
        }
        var sb = new StringBuilder("kroki:");
        foreach (var s in r.Steps)
            if (s.Dir != 0 && s.Dir != -2)
                sb.AppendFormat(CultureInfo.InvariantCulture, " {0}{1}({2:0})[{3}]{4}", s.Dir, s.Keep ? "k" : "", s.Angle, s.Lanes, s.HasFork ? "f" + s.ForkSide + (s.At - r.Cum[s.PointIndex]).ToString("0", CultureInfo.InvariantCulture) : "");
        Server.Log(sb.ToString());
    }

    // przy rozwidleniu strzalki pasow "w lewo/prawo" -> "lekko w lewo/prawo"
    static string SoftenLanes(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return lanes;
        var sb = new StringBuilder();
        foreach (char c in lanes) sb.Append(c);
        string x = sb.ToString();
        foreach (var kv in new[] { new[] { "12", "11" }, new[] { "13", "11" } }) x = ReplaceNum(x, kv[0], kv[1]);
        x = ReplaceNum(x, "2", "1"); x = ReplaceNum(x, "3", "1");
        return x;
    }

    // zamiana calych liczb w zapisie pasow ("2.12:2,0:" itd.)
    static string ReplaceNum(string s, string from, string to)
    {
        var parts = s.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string[] ba = parts[i].Split(':');
            string[] b = ba[0].Split('.');
            for (int k = 0; k < b.Length; k++) if (b[k] == from) b[k] = to;
            if (ba.Length > 1 && ba[1] == from) ba[1] = to;
            parts[i] = string.Join(".", b) + ":" + (ba.Length > 1 ? ba[1] : "");
        }
        return string.Join(",", parts);
    }

    static double Heading(RouteData r, double from, double to)
    {
        double ax, ay, bx, by;
        PosAt(r, from, out ax, out ay); PosAt(r, to, out bx, out by);
        return Math.Atan2(bx - ax, by - ay) * 180 / Math.PI;
    }

    static void PosAt(RouteData r, double s, out double x, out double y)
    {
        int n = r.X.Length;
        if (s <= 0) { x = r.X[0]; y = r.Y[0]; return; }
        if (s >= r.Cum[n - 1]) { x = r.X[n - 1]; y = r.Y[n - 1]; return; }
        int lo = 0, hi = n - 1;
        while (hi - lo > 1) { int m = (lo + hi) / 2; if (r.Cum[m] <= s) lo = m; else hi = m; }
        double t = (s - r.Cum[lo]) / Math.Max(1e-9, r.Cum[hi] - r.Cum[lo]);
        x = r.X[lo] + (r.X[hi] - r.X[lo]) * t; y = r.Y[lo] + (r.Y[hi] - r.Y[lo]) * t;
    }

    static double Sq(double v) { return v * v; }

    // Zlecenie trasy (nowe zlecenie anuluje poprzednie). Callback z watku routera.
    public void Request(double x, double y, double z, double heading, string company, string city, string cityName, Action<RouteData, string> cb)
    {
        if (!ready) { cb(null, Lang.T("srv.router_loading")); return; }
        int id;
        lock (sync) { id = nextId++; pendingId = id; pending = cb; }
        var ci = CultureInfo.InvariantCulture;
        string req = string.Format(ci, "{{\"id\":{0},\"x\":{1},\"y\":{2},\"z\":{3},\"heading\":{4},\"company\":{5},\"city\":{6},\"cityName\":{7}}}",
            id, x, y, z, heading, json.Serialize(company ?? ""), json.Serialize(city ?? ""), json.Serialize(cityName ?? ""));
        stdin.WriteLine(req);
    }

    public void Kill() { try { proc.Kill(); } catch { } }
}

// Polozenie ciezarowki na trasie, nastepny manewr, wykrywanie zjechania z trasy.
public class RouteTracker
{
    public readonly RouteData Route;
    int seg;                       // indeks odcinka (punkt seg -> seg+1)
    public double Along;           // przejechany dystans po trasie [m]
    public double OffDist;         // odleglosc od trasy [m]
    double offSince = -1;

    public RouteTracker(RouteData r) { Route = r; }

    public int Segment { get { return seg; } }

    public void Update(double x, double y, double nowSec)
    {
        var r = Route;
        int n = r.X.Length;
        // szukaj w oknie od biezacego odcinka (do przodu do 2 km, troche do tylu)
        double best = double.MaxValue; int bestSeg = seg; double bestAlong = Along;
        int from = seg;
        while (from > 0 && r.Cum[seg] - r.Cum[from] < 200) from--;
        for (int i = from; i < n - 1 && r.Cum[i] - r.Cum[seg] < 2000; i++)
        {
            double ax = r.X[i], ay = r.Y[i], dx = r.X[i + 1] - ax, dy = r.Y[i + 1] - ay;
            double l2 = dx * dx + dy * dy;
            double t = l2 > 0 ? ((x - ax) * dx + (y - ay) * dy) / l2 : 0;
            if (t < 0) t = 0; else if (t > 1) t = 1;
            double px = ax + t * dx - x, py = ay + t * dy - y, d = px * px + py * py;
            if (d < best) { best = d; bestSeg = i; bestAlong = r.Cum[i] + t * Math.Sqrt(l2); }
        }
        OffDist = Math.Sqrt(best);
        if (OffDist < 60) { seg = bestSeg; Along = bestAlong; }
        if (OffDist < 25) joined = true;
        if (OffDist > 35) { if (offSince < 0) offSince = nowSec; }
        else offSince = -1;
    }

    bool joined;   // ciezarowka byla juz na trasie (np. wyjechala z placu firmy na droge)

    // Zjechal z trasy na dluzej niz 3 s. Dopoki nie wjechal na trase (plac, parking): tylko gdy oddali sie bardzo.
    public bool OffRoute(double nowSec)
    {
        if (offSince < 0) return false;
        if (joined) return nowSec - offSince > 3;
        return OffDist > 400 && nowSec - offSince > 10;
    }

    // kolejne kroki z komunikatem (bez "prosto" bez wyboru pasa i startu) z odlegloscia, najwyzej max
    public List<KeyValuePair<RouteStep, double>> Upcoming(int max)
    {
        var r = new List<KeyValuePair<RouteStep, double>>();
        foreach (var s in Route.Steps)
        {
            if (Skip(s)) continue;
            double at = s.At;
            if (at > Along + 3) { r.Add(new KeyValuePair<RouteStep, double>(s, at - Along)); if (r.Count >= max) break; }
        }
        return r;
    }

    public RouteStep NextStep(out double dist)
    {
        foreach (var s in Route.Steps)
        {
            if (Skip(s)) continue;
            double at = s.At;
            if (at > Along + 3) { dist = at - Along; return s; }
        }
        dist = Math.Max(0, Route.Total - Along);
        return null;
    }

    // Kroki bez komunikatu: start, "prosto" bez wyboru pasa, "lekko w lewo/prawo" bez wyboru pasa
    // (router oznacza tak miejsca, gdzie glowna droga tylko lagodnie skreca obok bocznego wjazdu).
    // liczba pasow, ktorymi jedzie trasa (pasy "a.b:c", wlasciwy kierunek po dwukropku)
    public static Func<double, double, bool> LeftHandAt;     // ruch lewostronny w tym miejscu (UK), ustawia serwer z katalogu miast

    public static int ActiveLanes(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return 0;
        int n = 0;
        foreach (string l in lanes.Split( )) if (!l.EndsWith(":")) n++;
        return n;
    }

    // po ktorej stronie sa pasy trasy, gdy pozostale odchodza: -1 lewa, +1 prawa, 0 nie wiadomo / srodek
    public static int LaneSide(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return 0;
        string[] l = lanes.Split( );
        int first = -1, last = -1;
        for (int i = 0; i < l.Length; i++) if (!l[i].EndsWith(":")) { if (first < 0) first = i; last = i; }
        if (first < 0 || (first == 0 && last == l.Length - 1)) return 0;
        if (first == 0) return -1;
        if (last == l.Length - 1) return 1;
        return 0;
    }

    static bool Skip(RouteStep s)
    {
        // pomijamy tylko kroki bez zmiany drogi: koniec poprzedniego odcinka (-2), wlaczenie sie do ruchu (-1)
        // i jazde prosto przez wezel (0, takze "trzymaj sie pasa": dane pasow na prostej bywaja zle).
        // Lekkie odbicie od routera (1/11) to prawdziwe rozwidlenie albo zjazd z autostrady, nawet jesli kat jest maly
        // i brak danych o pasach, wiec zostaje.
        return s.Dir == -2 || s.Dir == -1 || (s.Dir == 0 && s.StaySide == 0);
    }
    // czy jest pas, ktorym NIE nalezy jechac (wtedy podpowiedz pasa ma sens)
    static bool HasLaneChoice(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return false;
        foreach (string l in lanes.Split(','))
            if (l.EndsWith(":")) return true;
        return false;
    }

    public double Remaining { get { return Math.Max(0, Route.Total - Along); } }
    public double Eta { get { return Route.Total > 0 ? Route.Duration * Remaining / Route.Total : 0; } }

    // typ manewru dla nawigacji i tekst w jezyku uzytkownika
    public static void Describe(RouteStep s, out string type, out string text)
    {
        string where = string.IsNullOrEmpty(s.Text) ? "" : ": " + s.Text;
        if (s.Keep)
        {
            bool r = s.Dir == 11;
            if (s.TakeExit) { type = r ? "SR" : "SL"; text = Lang.T(r ? "man.exit_right" : "man.exit_left") + where; return; }
            type = r ? "KR" : "KL";      // rozjazd (ikona: dwie galezie)
            text = Lang.T(r ? "man.keep_right" : "man.keep_left") + where;
            return;
        }
        switch (s.Dir)
        {
            case 1: type = "SL"; text = Lang.T("man.slight_left") + where; break;
            case 2: type = "L"; text = Lang.T("man.left") + where; break;
            case 3: type = "L"; text = Lang.T("man.sharp_left") + where; break;
            case 4: type = "U"; text = Lang.T("man.uturn") + where; break;
            case 11: type = "SR"; text = Lang.T("man.slight_right") + where; break;
            case 12: type = "R"; text = Lang.T("man.right") + where; break;
            case 13: type = "R"; text = Lang.T("man.sharp_right") + where; break;
            case 14: type = "U"; text = Lang.T("man.uturn") + where; break;
            case -1: type = "S"; text = Lang.T("man.merge") + where; break;
            case -3: type = "F"; text = Lang.T("man.finish") + where; break;
            case -4: type = "S"; text = Lang.T("man.ferry") + where; break;
            default:
                if (s.Dir >= 21 && s.Dir <= 29)
                {
                    type = "O" + s.Exit;
                    text = s.Exit > 0 ? Lang.F("man.roundabout_exit", s.Exit) + where : Lang.T("man.roundabout") + where;
                }
                else if (s.Dir == 0 && s.StaySide != 0)
                {
                    // prosto obok zjazdu: trzymaj sie strony, po ktorej zostaja pasy trasy
                    type = s.StaySide < 0 ? "KL" : "KR";
                    text = Lang.T(s.StaySide < 0 ? "man.keep_left" : "man.keep_right") + where;
                }
                else { type = "S"; text = Lang.T("man.straight") + where; }
                break;
        }
    }
}
