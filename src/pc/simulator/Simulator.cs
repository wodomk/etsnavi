// ETSNavi: symulator telemetrii (bez ETS2). Jedzie ciezarowka po sztucznej trasie
// i rozsyla dane do nawigacji po TCP.
//
// Protokol: linie tekstowe UTF-8 zakonczone '\n', pola rozdzielone '|'.
//   PC -> nawigacja
//     M|x,y;x,y;...                  droga w tle (polilinia, metry, y = polnoc)
//     P|x|y|tekst                    etykieta (miasto)
//     R|x,y;x,y;...                  trasa
//     T|kmh|limit|bieg|rpm|paliwo|pojemnosc|x|y|kurs|doCelu_m|eta_s|doManewru_m|typ|tekst|ulica|idxTrasy
//        typ manewru: L R SL SR S F (F = cel)
//     Q                              zamknij aplikacje na nawigacji
//   nawigacja -> PC
//     S|fps|ms_rysowania|...         statystyki
//
// Uzycie: Simulator.exe [--port 47001] [--rate 15] [--nokeys]
//   klawisze: q = zamknij nawigacje i wyjdz, p = pauza, + /: = przyspieszenie czasu, r = od poczatku
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Diagnostics;

struct V2
{
    public double X, Y;
    public V2(double x, double y) { X = x; Y = y; }
    public static V2 operator -(V2 a, V2 b) { return new V2(a.X - b.X, a.Y - b.Y); }
    public static V2 operator +(V2 a, V2 b) { return new V2(a.X + b.X, a.Y + b.Y); }
    public static V2 operator *(V2 a, double k) { return new V2(a.X * k, a.Y * k); }
    public double Len { get { return Math.Sqrt(X * X + Y * Y); } }
}

class Maneuver
{
    public int Vertex;
    public double At;
    public string Type, Text;
}

class Route
{
    public List<V2> P = new List<V2>();
    public List<int> Limit = new List<int>();      // limit odcinka zaczynajacego sie w wierzcholku i
    public List<string> Name = new List<string>(); // nazwa odcinka zaczynajacego sie w wierzcholku i
    public double[] Cum;
    public double[] VMax;                          // dopuszczalna predkosc w wierzcholku [m/s]
    public List<Maneuver> Man = new List<Maneuver>();
    public double Total { get { return Cum[Cum.Length - 1]; } }

    public void Add(double x, double y, int limit, string name)
    {
        P.Add(new V2(x, y)); Limit.Add(limit); Name.Add(name);
    }

    // Krzywa Catmulla-Roma przez punkty kontrolne; limit/nazwa dotycza przesla zaczynajacego sie w danym punkcie.
    // Pierwszy punkt kontrolny musi byc ostatnim punktem trasy.
    public void AddCurve(V2[] c, int[] lim, string[] nm, double step)
    {
        for (int i = 0; i < c.Length - 1; i++)
        {
            V2 p0 = c[Math.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Math.Min(i + 2, c.Length - 1)];
            int n = Math.Max(2, (int)Math.Ceiling((p2 - p1).Len / step));
            Limit[Limit.Count - 1] = lim[i]; Name[Name.Count - 1] = nm[i];
            for (int k = 1; k <= n; k++)
            {
                double t = (double)k / n, t2 = t * t, t3 = t2 * t;
                V2 q = (p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * t2 + (p1 * 3 - p0 - p2 * 3 + p3) * t3) * 0.5;
                Add(q.X, q.Y, lim[i], nm[i]);
            }
        }
    }

    static double Heading(V2 a, V2 b) { return Math.Atan2(b.X - a.X, b.Y - a.Y) * 180 / Math.PI; }
    static double Norm(double d) { while (d > 180) d -= 360; while (d < -180) d += 360; return d; }

    public void Finish()
    {
        int n = P.Count;
        Cum = new double[n];
        for (int i = 1; i < n; i++) Cum[i] = Cum[i - 1] + (P[i] - P[i - 1]).Len;
        VMax = new double[n];
        for (int i = 0; i < n; i++)
        {
            double v = Limit[i] / 3.6;
            if (i > 0 && i < n - 1)
            {
                double d = Math.Abs(Norm(Heading(P[i], P[i + 1]) - Heading(P[i - 1], P[i]))) * Math.PI / 180;
                double seg = Math.Min((P[i] - P[i - 1]).Len, (P[i + 1] - P[i]).Len);
                double r = d > 1e-3 ? seg / d : 1e9;
                double vc = Math.Sqrt(1.6 * r);                // przyspieszenie boczne 1.6 m/s2
                if (d > 1.0) vc = Math.Min(vc, 15 / 3.6);      // ostry skret na skrzyzowaniu
                v = Math.Min(v, Math.Max(vc, 12 / 3.6));
            }
            VMax[i] = v;
        }
        VMax[n - 1] = 0;

        for (int i = 1; i < n - 1; i++)
        {
            double d = Norm(Heading(P[i], P[i + 1]) - Heading(P[i - 1], P[i]));
            bool rename = Name[i] != Name[i - 1];
            if (Math.Abs(d) < 25 && !rename) continue;
            string type, text;
            if (d >= 60) { type = "R"; text = Lang.T("man.right") + ": " + Name[i]; }
            else if (d <= -60) { type = "L"; text = Lang.T("man.left") + ": " + Name[i]; }
            else if (d >= 25) { type = "SR"; text = Lang.T("man.slight_right") + ": " + Name[i]; }
            else if (d <= -25) { type = "SL"; text = Lang.T("man.slight_left") + ": " + Name[i]; }
            else { type = "S"; text = Lang.T("man.straight") + ": " + Name[i]; }
            Man.Add(new Maneuver { Vertex = i, At = Cum[i], Type = type, Text = text });
        }
        Man.Add(new Maneuver { Vertex = n - 1, At = Total, Type = "F", Text = Lang.F("man.dest", Name[n - 2]) });
    }

    public int SegAt(double s)
    {
        int lo = 0, hi = Cum.Length - 2;
        while (lo < hi) { int m = (lo + hi + 1) / 2; if (Cum[m] <= s) lo = m; else hi = m - 1; }
        return lo;
    }

    public V2 PosAt(double s)
    {
        if (s <= 0) return P[0];
        if (s >= Total) return P[P.Count - 1];
        int i = SegAt(s);
        double t = (s - Cum[i]) / (Cum[i + 1] - Cum[i]);
        return P[i] + (P[i + 1] - P[i]) * t;
    }
}

static class World
{
    public static Route BuildRoute()
    {
        var r = new Route();
        r.Add(150, 0, 50, "ul. Magazynowa");
        r.Add(150, 450, 50, "ul. Polna");
        r.Add(750, 450, 50, "ul. Szeroka");
        r.Add(750, 900, 50, "ul. Szeroka");
        r.AddCurve(
            new[] { new V2(750, 900), new V2(760, 1150), new V2(950, 1550), new V2(1800, 2600), new V2(3000, 3500),
                    new V2(4500, 4200), new V2(6000, 5000), new V2(7200, 6200), new V2(7800, 7300), new V2(7950, 7950) },
            new[] { 60, 60, 90, 90, 90, 90, 90, 90, 90 },
            new[] { "Wjazd na A2", "Wjazd na A2", "A2 Brzegowo", "A2 Brzegowo", "A2 Brzegowo", "A2 Brzegowo", "A2 Brzegowo", "A2 Brzegowo", "A2 Brzegowo" },
            40);
        r.Limit[r.Limit.Count - 1] = 60; r.Name[r.Name.Count - 1] = "Zjazd 14: Brzegowo";
        r.Add(8100, 8300, 50, "ul. Kolejowa");
        r.Add(8100, 8600, 50, "ul. Przemysłowa");
        r.Add(8550, 8600, 30, "Baza transportowa");
        r.Add(8550, 8850, 0, "");
        r.Finish();
        return r;
    }

    public static List<string> MapLines()
    {
        var l = new List<string>();
        Grid(l, 0, 0, 900, 900, 150);
        Grid(l, 8100, 8300, 8700, 8900, 150);
        l.Add(Poly(new[] { 1800, 2600, 3500, 1300, 5000, 600, 9000, -500 }));            // A4
        l.Add(Poly(new[] { 6000, 5000, 5400, 5900, 4800, 6500, 4000, 9000 }));
        l.Add(Poly(new[] { 8700, 8600, 9600, 8900, 10500, 9500 }));
        l.Add(Poly(new[] { 900, 450, 1600, 300, 2600, -200 }));
        l.Add(Poly(new[] { 8400, 8900, 8300, 9700, 8500, 10800 }));
        l.Add("P|450|520|Kamieniec");
        l.Add("P|8400|8760|Brzegowo");
        l.Add("P|4400|4000|A2");
        l.Add("P|3500|1100|A4");
        return l;
    }

    static void Grid(List<string> l, int x0, int y0, int x1, int y1, int step)
    {
        for (int x = x0; x <= x1; x += step) l.Add(Poly(new[] { x, y0 - step, x, y1 + step }));
        for (int y = y0; y <= y1; y += step) l.Add(Poly(new[] { x0 - step, y, x1 + step, y }));
    }

    static string Poly(int[] xy)
    {
        var sb = new StringBuilder("M|");
        for (int i = 0; i < xy.Length; i += 2) { if (i > 0) sb.Append(';'); sb.Append(xy[i]).Append(',').Append(xy[i + 1]); }
        return sb.ToString();
    }

    public static string RouteLine(Route r)
    {
        var sb = new StringBuilder("R|");
        for (int i = 0; i < r.P.Count; i++)
        {
            if (i > 0) sb.Append(';');
            sb.Append(r.P[i].X.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.P[i].Y.ToString("0.0", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}

class Truck
{
    readonly Route r;
    public double S, V, Fuel = 410, FuelCap = 600, T, ArrivedFor;

    static readonly double[] GearTop = { 6, 10, 14, 19, 25, 32, 40, 49, 59, 70, 82, 95, 200 };

    public Truck(Route route) { r = route; }

    public void Reset() { S = 0; V = 0; ArrivedFor = 0; }

    public void Step(double dt)
    {
        T += dt;
        if (S >= r.Total - 0.5)
        {
            V = 0; ArrivedFor += dt;
            if (ArrivedFor > 6) { Reset(); if (Fuel < FuelCap * 0.2) Fuel = FuelCap * 0.9; }
            return;
        }
        int seg = r.SegAt(S);
        double allowed = r.Limit[seg] / 3.6;
        for (int i = seg + 1; i < r.Cum.Length && r.Cum[i] - S < 600; i++)
            allowed = Math.Min(allowed, Math.Sqrt(r.VMax[i] * r.VMax[i] + 2 * 1.6 * (r.Cum[i] - S)));
        // kierowca czasem lekko przekracza limit (sprawdzenie czerwonej predkosci)
        double target = allowed * (1.0 + 0.06 * Math.Sin(T / 25.0));
        if (r.Total - S < 3) target = Math.Min(target, 1);
        if (V < target) V = Math.Min(target, V + Math.Max(0.3, 1.4 - V / 30) * dt);
        else V = Math.Max(target, V - 2.2 * dt);
        S = Math.Min(r.Total, S + V * dt);
        Fuel = Math.Max(0, Fuel - V * dt * 0.00035);
    }

    public string Line()
    {
        var ci = CultureInfo.InvariantCulture;
        double kmh = V * 3.6;
        int seg = r.SegAt(S);
        V2 pos = r.PosAt(S), a = r.PosAt(S - 6), b = r.PosAt(S + 6);
        if (S + 6 > r.Total) { a = r.PosAt(r.Total - 12); b = r.P[r.P.Count - 1]; }
        double heading = Math.Atan2(b.X - a.X, b.Y - a.Y) * 180 / Math.PI;
        if (heading < 0) heading += 360;

        int gear = 0, rpm = 650;
        if (kmh > 0.5)
        {
            gear = 1;
            while (gear < 12 && kmh >= GearTop[gear - 1]) gear++;
            double lo = gear > 1 ? GearTop[gear - 2] : 0, hi = GearTop[gear - 1];
            rpm = (int)(1000 + Math.Min(1, (kmh - lo) / (hi - lo)) * 800);
        }

        Maneuver next = null;
        foreach (var m in r.Man) if (m.At > S + 1) { next = m; break; }
        if (next == null) next = r.Man[r.Man.Count - 1];

        double eta = 0;
        for (int i = seg; i < r.P.Count - 1; i++)
        {
            double len = r.Cum[i + 1] - Math.Max(r.Cum[i], S);
            if (len > 0) eta += len / Math.Max(3, r.Limit[i] / 3.6 * 0.85);
        }

        return string.Join("|", new[] {
            "T", kmh.ToString("0.0", ci), r.Limit[seg].ToString(ci), gear.ToString(ci), rpm.ToString(ci),
            Fuel.ToString("0.0", ci), FuelCap.ToString("0", ci),
            pos.X.ToString("0.0", ci), pos.Y.ToString("0.0", ci), heading.ToString("0.0", ci),
            (r.Total - S).ToString("0", ci), eta.ToString("0", ci), Math.Max(0, next.At - S).ToString("0", ci),
            next.Type, next.Text, r.Name[seg], seg.ToString(ci) });
    }
}

static class Program
{
    static int simTick;

    static int Main(string[] args)
    {
        Lang.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang"), Environment.GetEnvironmentVariable("ETSNAVI_LANG") ?? "pl");
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
        int port = 47001, rate = 15; bool keys = true;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--port") port = int.Parse(args[++i]);
            else if (args[i] == "--rate") rate = int.Parse(args[++i]);
            else if (args[i] == "--nokeys") keys = false;
            else if (args[i] == "--sendquit") return Server.SendQuit(port);
        }

        Route route = World.BuildRoute();
        var welcome = World.MapLines();
        welcome.Insert(0, "W|sim");          // swiat sztuczny: nawigacja nie laduje mapy ETS2 z karty
        welcome.Insert(1, "L|" + Lang.Code);
        welcome.Add(World.RouteLine(route));
        var truck = new Truck(route);
        var srv = new Server(port, welcome);
        Server.Log(string.Format(Lang.T("sim.started"),
            port, route.Total / 1000, route.Man.Count, rate));
        if (keys) Server.Log(Lang.T("sim.keys"));

        double scale = 1; bool paused = false;
        var sw = Stopwatch.StartNew();
        long next = 0, lastLog = 0;
        int periodMs = 1000 / rate;
        while (true)
        {
            if (keys && Console.KeyAvailable)
            {
                char k = Console.ReadKey(true).KeyChar;
                if (k == 'q') { srv.Broadcast("Q"); Thread.Sleep(300); return 0; }
                if (k == 'p') { paused = !paused; Server.Log(Lang.T(paused ? "sim.paused" : "sim.driving")); }
                if (k == '+') { scale = Math.Min(16, scale * 2); Server.Log(Lang.F("sim.speed", scale)); }
                if (k == '-') { scale = Math.Max(1, scale / 2); Server.Log(Lang.F("sim.speed", scale)); }
                if (k == 'r') { truck.Reset(); Server.Log(Lang.T("sim.restart")); }
            }
            if (!paused)
            {
                double dt = periodMs / 1000.0 * scale;
                int sub = (int)Math.Ceiling(scale);
                for (int i = 0; i < sub; i++) truck.Step(dt / sub);
            }
            srv.Broadcast(truck.Line());
            // przykladowe dane z gry i zdarzenia, zeby bylo widac pasek informacji i banery bez gry
            if (++simTick % 8 == 0)
                srv.Broadcast("I|" + Math.Max(0, 300 - simTick / 15) + "|" + Math.Max(0, 420 - simTick / 15) + "|12450|Elektronika|18000|0.310|840|1|80||1");
            if (simTick == 450) srv.Broadcast("EV|toll|25");
            if (simTick == 900) srv.Broadcast("EV|refuel|340");

            if (sw.ElapsedMilliseconds - lastLog > 10000)
            {
                lastLog = sw.ElapsedMilliseconds;
                Server.Log(string.Format(Lang.T("sim.status"),
                    truck.V * 3.6, truck.S / 1000, route.Total / 1000, srv.Count));
            }
            next += periodMs;
            long wait = next - sw.ElapsedMilliseconds;
            if (wait > 0) Thread.Sleep((int)wait); else next = sw.ElapsedMilliseconds;
        }
    }
}
