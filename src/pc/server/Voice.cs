// Lektor: decyduje kiedy i co powiedziec, wysyla do nawigacji liste numerow nagran (V|00.04.11.13).
// Numery nagran glosow TomTom: data/voices/phrases.md
using System;
using System.Collections.Generic;

public class TomTomAnnouncer : IAnnouncer
{
    const int ZA = 0, METRACH = 11, ARRIVE = 12, RIGHT = 13, LEFT = 56, SLIGHT_L = 27, SLIGHT_R = 28,
              SHARP_L = 50, SHARP_R = 51, UTURN = 55, KEEP_LEFT_LANE = 33, KEEP_RIGHT_LANE = 34,
              AHEAD = 52, FERRY = 53, THEN = 54, ROUND = 40, EXIT1 = 41, GO = 30;
    // dostepne odleglosci i ich nagrania
    static readonly int[] Dist = { 800, 700, 600, 500, 400, 300, 200, 100, 80, 50 };
    static readonly int[] DistSample = { 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };

    readonly HashSet<string> done = new HashSet<string>();
    RouteData route;
    bool greeted;

    public void Reset() { done.Clear(); route = null; greeted = false; }
    public double Scale { get; set; }

    // glosy TomTom maja nagrania odleglosci tylko do 800 m: dalsze (po przeliczeniu na skale gry) mowimy bez liczby
    List<int> SayScaled(double meters, int instr, bool far)
    {
        double m = meters * Math.Max(1, Scale);
        if (m > 850) return far ? null : new List<int> { instr };
        return Say(m, instr);
    }

    // IAnnouncer: nagrania TomToma to pliki "NN.wav"
    public List<string> Next(RouteTracker t, double speedMs)
    {
        var s = Update(t, speedMs);
        if (s == null) return null;
        var r = new List<string>();
        foreach (int n in s) r.Add(n.ToString("00"));
        return r;
    }
    public List<string> OffRoute() { return null; }
    public List<string> Speeding(double kmh, int limit) { return null; }

    // Zwraca sekwencje nagran do odtworzenia albo null.
    public List<int> Update(RouteTracker t, double speedMs)
    {
        if (t.Route != route) { route = t.Route; done.Clear(); }
        if (!greeted) { greeted = true; return new List<int> { GO }; }

        double v = Math.Max(speedMs, 4);
        // Odleglosc mowiona ma sie zgadzac w chwili, gdy pada liczba (~1,2 s od startu komunikatu),
        // wiec komunikat startuje wczesniej o v * Lead. Progi: daleki ~20 s, bliski ~7 s przed manewrem.
        int farB = Bucket(Clamp(v * 20, 300, 800)), nearB = Bucket(Clamp(v * 7, 50, 200));
        if (nearB >= farB) nearB = Bucket(farB - 1);
        double farD = farB + v * Lead, nearD = nearB + v * Lead, nowD = Clamp(v * 2.2 + 8, 15, 70);

        var steps = t.Upcoming(2);
        if (steps.Count == 0) return null;
        var s = steps[0];
        RouteStep step = s.Key; double d = s.Value;
        string id = step.PointIndex + ":" + step.Dir;
        int instr = Instruction(step);
        if (instr < 0) return null;

        // dojazd do celu: tylko na koncu
        if (step.Dir == -3)
        {
            if (d <= Math.Max(nowD, 40) && done.Add(id + "now")) return new List<int> { ARRIVE };
            return null;
        }

        List<int> seq = null;
        double now = Environment.TickCount / 1000.0;
        bool quiet = now - lastSpoken < MinGap;             // poprzedni komunikat jeszcze trwa
        if (d <= nowD)
        {
            if (done.Add(id + "now")) { done.Add(id + "near"); done.Add(id + "far"); seq = new List<int> { instr }; }
        }
        else if (d <= nearD)
        {
            // spozniona zapowiedz (juz duzo blizej niz prog) przepada: nie mowimy nieaktualnej liczby
            if (!quiet && d >= nearB * 0.75 && done.Add(id + "near")) { done.Add(id + "far"); seq = SayScaled(d - v * Lead, instr, false); }
            else if (d < nearB * 0.75) { done.Add(id + "near"); done.Add(id + "far"); }
        }
        else if (d <= farD)
        {
            if (!quiet && d >= farB * 0.85 && d > nearD + v * MinGap && done.Add(id + "far")) seq = SayScaled(d - v * Lead, instr, true);
            else if (d < farB * 0.85) done.Add(id + "far");
        }
        if (seq == null) return null;
        lastSpoken = now;

        // "nastepnie ..." gdy kolejny manewr jest tuz za tym
        if (steps.Count > 1 && steps[1].Value - d < 200 && seq.Count > 0 && d <= nearD)
        {
            int i2 = Instruction(steps[1].Key);
            if (i2 >= 0 && steps[1].Key.Dir != -3) { seq.Add(THEN); seq.Add(i2); }
        }
        return seq;
    }

    const double Lead = 1.2;      // s od startu komunikatu do wypowiedzenia liczby
    const double MinGap = 4.0;    // s: minimalny odstep miedzy komunikatami z odlegloscia
    double lastSpoken = -100;

    // najwieksza nagrana odleglosc <= d
    static int Bucket(double d)
    {
        for (int i = 0; i < Dist.Length; i++) if (d >= Dist[i]) return Dist[i];
        return Dist[Dist.Length - 1];
    }

    // "Za <odleglosc> metrach <polecenie>", odleglosc co 50 m skladana z nagran:
    // 150 = "stu" + "pieciudziesieciu", 250 = "dwustu" + "piecdziesieciu" itd.; ponizej 100: 80 lub 50.
    const int NUM50 = 1, NUM80 = 2;
    static readonly int[] Hundreds = { 0, 3, 4, 5, 6, 7, 8, 9, 10 };   // 100..800 -> nagranie

    static List<int> Say(double meters, int instr)
    {
        var s = new List<int> { ZA };
        int m = (int)(Math.Floor(meters / 50) * 50);
        if (m > 800) m = 800;
        if (m < 100)
        {
            if (meters >= 80) s.Add(NUM80); else s.Add(NUM50);
        }
        else
        {
            s.Add(Hundreds[m / 100]);
            if (m % 100 == 50) s.Add(NUM50);
        }
        s.Add(METRACH);
        s.Add(instr);
        return s;
    }

    static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

    // nagranie polecenia dla kroku trasy (BranchType z truckermudgeon), -1 = bez komunikatu
    const int KEEP_LEFT = 31, KEEP_RIGHT = 32;

    static int Instruction(RouteStep s)
    {
        if (s.Keep && s.TakeExit) return s.Dir == 11 ? 38 : 37;                 // "Zjedz w prawo / w lewo"
        if (s.Keep) return s.Dir == 11 ? KEEP_RIGHT : KEEP_LEFT;
        if (s.Dir == 0 && s.StaySide != 0) return s.StaySide < 0 ? 22 : 23;     // "Jedz prosto, trzymaj sie lewej / prawej strony"
        switch (s.Dir)
        {
            case 1: return SLIGHT_L;
            case 2: return LEFT;
            case 3: return SHARP_L;
            case 4: case 14: return UTURN;
            case 11: return SLIGHT_R;
            case 12: return RIGHT;
            case 13: return SHARP_R;
            case -3: return ARRIVE;
            case -4: return FERRY;
            case 0: return LaneKeep(s.Lanes);
            default:
                if (s.Dir >= 21 && s.Dir <= 29) return s.Exit >= 1 && s.Exit <= 6 ? EXIT1 + s.Exit - 1 : ROUND;
                return -1;
        }
    }

    // prosto z wyborem pasa: wlasciwe pasy po lewej / po prawej
    static int LaneKeep(string lanes)
    {
        if (string.IsNullOrEmpty(lanes)) return -1;
        string[] l = lanes.Split(',');
        int first = -1, last = -1;
        for (int i = 0; i < l.Length; i++) if (!l[i].EndsWith(":")) { if (first < 0) first = i; last = i; }
        if (first < 0 || (first == 0 && last == l.Length - 1)) return -1;
        if (last < l.Length - 1 && first == 0) return KEEP_LEFT_LANE;
        if (first > 0 && last == l.Length - 1) return KEEP_RIGHT_LANE;
        return AHEAD;
    }
}

