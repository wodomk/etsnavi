// Lektor dla glosow AutoMapy (nazwane nagrania, np. "za", "300", "50", "metrow", "w_prawo").
// Nawigacja dostaje V|za.300.50.metrow.w_prawo i odtwarza pliki <nazwa>.wav z katalogu voice.
using System;
using System.Collections.Generic;

public interface IAnnouncer
{
    void Reset();
    List<string> Next(RouteTracker t, double speedMs);   // komunikat o manewrze albo null
    List<string> OffRoute();                             // zjechanie z trasy
    List<string> Speeding(double kmh, int limit);        // ostrzezenie o predkosci albo null
    double Scale { get; set; }                           // skala odleglosci gry: mowiona odleglosc = metry swiata razy skala
}

// zegar lektora w sekundach; test tras (src/tools/routetest) podstawia czas symulacji
public static class AnnounceClock
{
    public static Func<double> Source = () => Environment.TickCount / 1000.0;
    public static double Now { get { return Source(); } }
}

public class AutomapaAnnouncer : IAnnouncer
{
    readonly HashSet<string> done = new HashSet<string>();
    RouteData route;
    bool greeted;
    double lastSpoken = -100, speedingSince = -1, lastSpeedWarn = -100, lastOffRoute = -100;
    const double Lead = 1.2, MinGap = 4.0;

    static double Now { get { return AnnounceClock.Now; } }

    public void Reset() { done.Clear(); route = null; greeted = false; }
    public double Scale { get; set; }

    public List<string> OffRoute()
    {
        if (Now - lastOffRoute < 20) return null;
        lastOffRoute = Now; lastSpoken = Now;
        return new List<string> { "poza_trasa" };
    }

    // "zwolnij" gdy przekroczenie o ponad 5 km/h trwa 3 s, najwyzej raz na minute
    public List<string> Speeding(double kmh, int limit)
    {
        if (limit <= 0 || kmh <= limit + 5) { speedingSince = -1; return null; }
        if (speedingSince < 0) speedingSince = Now;
        if (Now - speedingSince < 3 || Now - lastSpeedWarn < 60 || Now - lastSpoken < MinGap) return null;
        lastSpeedWarn = Now; lastSpoken = Now;
        return new List<string> { "zwolnij" };
    }

    public List<string> Next(RouteTracker t, double speedMs)
    {
        if (t.Route != route) { route = t.Route; done.Clear(); }
        if (!greeted) { greeted = true; lastSpoken = Now; return new List<string> { "witam" }; }

        double v = Math.Max(speedMs, 4);
        double farT = Clamp(v * 20, 300, 1000), nearT = Clamp(v * 7, 50, 250);
        double farD = farT + v * Lead, nearD = nearT + v * Lead, nowD = Clamp(v * 2.2 + 8, 15, 70);

        var steps = t.Upcoming(2);
        if (steps.Count == 0) return null;
        RouteStep step = steps[0].Key; double d = steps[0].Value;
        string id = step.PointIndex + ":" + step.Dir;
        List<string> instr = Instruction(step);
        if (instr == null) return null;

        if (step.Dir == -3)   // cel
        {
            if (d <= Math.Max(nowD, 40) && done.Add(id + "now")) { lastSpoken = Now; return new List<string> { "jestes_u_celu" }; }
            return null;
        }

        List<string> seq = null;
        bool quiet = Now - lastSpoken < MinGap;
        if (d <= nowD)
        {
            if (done.Add(id + "now"))
            {
                done.Add(id + "near"); done.Add(id + "far");
                seq = new List<string> { "teraz" }; seq.AddRange(instr);
            }
        }
        else if (d <= nearD)
        {
            if (!quiet && d >= nearT * 0.75 && done.Add(id + "near")) { done.Add(id + "far"); seq = Distance((d - v * Lead) * Math.Max(1, Scale)); seq.AddRange(instr); }
            else if (d < nearT * 0.75) { done.Add(id + "near"); done.Add(id + "far"); }
        }
        else if (d <= farD)
        {
            if (!quiet && d >= farT * 0.85 && d > nearD + v * MinGap && done.Add(id + "far")) { seq = Distance((d - v * Lead) * Math.Max(1, Scale)); seq.AddRange(instr); }
            else if (d < farT * 0.85) done.Add(id + "far");
        }
        if (seq == null) return null;

        // "potem ..." gdy kolejny manewr jest tuz za tym
        if (steps.Count > 1 && steps[1].Value - d < 200 && d <= nearD && steps[1].Key.Dir != -3)
        {
            var i2 = Instruction(steps[1].Key);
            if (i2 != null) { seq.Add("potem"); seq.AddRange(i2); }
        }
        lastSpoken = Now;
        return seq;
    }

    static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

    // "za" + liczba + jednostka; ponizej 100 m co 10 m, ponizej 1 km co 50 m, dalej pelne kilometry
    static List<string> Distance(double meters)
    {
        var s = new List<string> { "za" };
        if (meters >= 950)
        {
            int km = (int)Math.Round(meters / 1000);
            if (km <= 1) { s.Add("kilometr"); return s; }
            km = Math.Min(km, 999);
            s.AddRange(Number(km));
            int k10 = km % 10, k100 = km % 100;
            s.Add((k10 >= 2 && k10 <= 4 && (k100 < 12 || k100 > 14)) ? "kilometry" : "kilometrow");
            return s;
        }
        int n = meters < 100 ? Math.Max(10, (int)(meters / 10) * 10) : (int)(meters / 50) * 50;
        s.AddRange(Number(n));
        int r10 = n % 10, r100 = n % 100;
        s.Add(n == 1 ? "metr" : (r10 >= 2 && r10 <= 4 && (r100 < 12 || r100 > 14)) ? "metry" : "metrow");
        return s;
    }

    // liczba 1..999 z nagran: setki, dziesiatki, 1..19
    static List<string> Number(int n)
    {
        var s = new List<string>();
        if (n >= 100) s.Add((n / 100 * 100).ToString());
        int r = n % 100;
        if (r >= 20) { s.Add((r / 10 * 10).ToString()); if (r % 10 > 0) s.Add((r % 10).ToString()); }
        else if (r > 0) s.Add(r.ToString());
        return s;
    }

    static List<string> L(params string[] a) { return new List<string>(a); }

    static List<string> Instruction(RouteStep s)
    {
        if (s.Keep && s.TakeExit) return L(s.Dir == 11 ? "zjedz_w_prawo" : "zjedz_w_lewo");
        if (s.Keep) return L(s.Dir == 11 ? "trzymaj_sie_prawego" : "trzymaj_sie_lewego");
        if (s.Dir == 0 && s.StaySide != 0) return L(s.StaySide < 0 ? "trzymaj_sie_lewego" : "trzymaj_sie_prawego");
        switch (s.Dir)
        {
            case 1: return L("lekko_w_lewo");
            case 2: return L("w_lewo");
            case 3: return L("ostro_w_lewo");
            case 4: return L("zawroc_w_lewo");
            case 11: return L("lekko_w_prawo");
            case 12: return L("w_prawo");
            case 13: return L("ostro_w_prawo");
            case 14: return L("zawroc_w_prawo");
            case 29: return L("zjedz_z_ronda");
            case -3: return L("jestes_u_celu");
            case 0: return LaneKeep(s.Lanes);
        }
        if (s.Dir >= 21 && s.Dir <= 28)
        {
            string[] r = { "na_rondzie_ostro_w_prawo", "na_rondzie_w_prawo", "na_rondzie_lekko_w_prawo", "na_rondzie_prosto",
                           "na_rondzie_lekko_w_lewo", "na_rondzie_w_lewo", "na_rondzie_ostro_w_lewo", "zawroc_na_rondzie" };
            var l = L(r[s.Dir - 21]);
            if (s.Exit >= 1 && s.Exit <= 9) { l.Add(s.Exit + "y"); l.Add("wyjazd"); }
            return l;
        }
        return null;
    }

    static List<string> LaneKeep(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return null;
        string[] l = lanes.Split(',');
        int first = -1, last = -1;
        for (int i = 0; i < l.Length; i++) if (!l[i].EndsWith(":")) { if (first < 0) first = i; last = i; }
        if (first < 0 || (first == 0 && last == l.Length - 1)) return null;
        if (first == 0) return L("trzymaj_sie_lewego");
        if (last == l.Length - 1) return L("trzymaj_sie_prawego");
        return L("prosto");
    }
}
