using System;
using System.Collections.Generic;
using System.Globalization;

namespace EtsNavi
{
    public struct P2
    {
        public float X, Y;
        public P2(float x, float y) { X = x; Y = y; }
    }

    public class Telemetry
    {
        public float Speed, Fuel, FuelCap, X, Y, Heading, DistRemain, Eta, NextDist;
        public float Scale = 1;   // skala odleglosci gry (km w GPS-ie gry na metr swiata); NextDist jest w metrach swiata
        public int Limit, Gear, Rpm, RouteIdx;
        public string NextType = "", NextText = "", Street = "";
        public int Stamp;   // Environment.TickCount przy odbiorze
        public long GameMinutes = -1;   // zegar gry (minuty od pn 00:00 dnia 0), -1 = brak (symulator)
        public Lane[] Lanes;            // pasy przy nastepnym manewrze (null = brak danych)

        public Telemetry Clone() { return (Telemetry)MemberwiseClone(); }
    }

    public class Lane
    {
        public const int None = -99;
        public int[] Branches;   // BranchType: 0 prosto, 1-4 w lewo (lekko, w lewo, ostro, zawroc), 11-14 w prawo, -1 wlaczenie
        public int Active;       // kierunek, ktorym jedzie trasa tym pasem, albo None
    }

    // stan pojazdu z linii VS (pc/server/Vehicle.cs: VehicleState.Line)
    public class Vehicle
    {
        public bool Parking, Low, High, Beacon, Hazard, Wipers, Engine, Cruise, ParkBrake, MotorBrake, DiffLock, LiftAxle, AirWarn;
        public int CruiseKmh, Retarder, RetarderMax, Fuel, FuelCap, Range, AdBlue, AdBlueCap, Air, OilTemp, WaterTemp,
                   TruckDmg, TrailerDmg, CargoDmg, Odometer;
        public string Cargo = "", CargoMass = "";
    }

    public class Item
    {
        public string Token, Name;
    }

    public class Road
    {
        public P2[] Pts;
        public float MinX, MinY, MaxX, MaxY;

        public Road(P2[] pts)
        {
            Pts = pts;
            MinX = MinY = float.MaxValue; MaxX = MaxY = float.MinValue;
            foreach (P2 p in pts)
            {
                if (p.X < MinX) MinX = p.X; if (p.X > MaxX) MaxX = p.X;
                if (p.Y < MinY) MinY = p.Y; if (p.Y > MaxY) MaxY = p.Y;
            }
        }
    }

    public class MapLabel
    {
        public P2 Pos;
        public string Text;
    }

    // Wspolny stan: piszy watek sieci, czyta watek UI (pod lockiem na Sync).
    public static class State
    {
        public static readonly object Sync = new object();
        public static Telemetry Tele;
        public static List<Road> Roads = new List<Road>();
        public static List<MapLabel> Labels = new List<MapLabel>();
        public static P2[] Route = new P2[0];
        static List<P2> RouteBuild;
        public static bool Connected;
        public static string World = "";      // "sim" albo "ets2" (linia W|...)
        public static Vehicle Veh;            // ostatni stan pojazdu (null = brak)
        public static InfoData Info;          // dane z gry poza trasa (linia I|)
        public static bool EnterHint;         // serwer: ciezarowka stoi przy bramce, porcie albo stacji paliw (linia EN|)
        public static List<GameEvent> Events = new List<GameEvent>();   // zdarzenia do pokazania (linia EV|)
        public static Dictionary<string, bool> Keys = new Dictionary<string, bool>();   // akcje z przypisanym klawiszem
        public static Item[] Countries, Cities, Companies;                              // listy do wyboru celu
        public static string CitiesOf = "", CompaniesOf = "";
        public static bool QuitRequested;
        public static string Status = "";

        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        static float F(string s) { return float.Parse(s, Ci); }
        static int I(string s) { return int.Parse(s, Ci); }

        static P2[] ParsePoly(string s)
        {
            string[] pts = s.Split(';');
            var r = new P2[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                string[] xy = pts[i].Split(',');
                r[i] = new P2(F(xy[0]), F(xy[1]));
            }
            return r;
        }

        // "2:2,12:" -> pasy od lewej; kazdy: kierunki (BranchType) i wlasciwy kierunek (lub -99 = pas niewlasciwy)
        static Lane[] ParseLanes(string s)
        {
            if (s.Length == 0) return null;
            string[] parts = s.Split(',');
            var r = new Lane[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string[] ba = parts[i].Split(':');
                string[] bs = ba[0].Split('.');
                var l = new Lane();
                l.Branches = new int[bs.Length];
                for (int k = 0; k < bs.Length; k++) l.Branches[k] = bs[k].Length > 0 ? int.Parse(bs[k]) : 0;
                l.Active = ba.Length > 1 && ba[1].Length > 0 ? int.Parse(ba[1]) : Lane.None;
                r[i] = l;
            }
            return r;
        }

        static Item[] ParseItems(string s)
        {
            if (s.Length == 0) return new Item[0];
            string[] p = s.Split(';');
            var r = new Item[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                int e = p[i].IndexOf('=');
                var it = new Item();
                it.Token = e < 0 ? p[i] : p[i].Substring(0, e);
                it.Name = e < 0 ? p[i] : p[i].Substring(e + 1);
                r[i] = it;
            }
            return r;
        }

        static Vehicle ParseVehicle(string[] f)
        {
            var v = new Vehicle();
            int i = 1;
            v.Parking = f[i++] == "1"; v.Low = f[i++] == "1"; v.High = f[i++] == "1"; v.Beacon = f[i++] == "1"; v.Hazard = f[i++] == "1";
            v.Wipers = f[i++] == "1"; v.Engine = f[i++] == "1"; v.Cruise = f[i++] == "1"; v.CruiseKmh = I(f[i++]);
            v.Retarder = I(f[i++]); v.RetarderMax = I(f[i++]);
            v.ParkBrake = f[i++] == "1"; v.MotorBrake = f[i++] == "1"; v.DiffLock = f[i++] == "1"; v.LiftAxle = f[i++] == "1";
            v.Fuel = I(f[i++]); v.FuelCap = I(f[i++]); v.Range = I(f[i++]); v.AdBlue = I(f[i++]); v.AdBlueCap = I(f[i++]);
            v.Air = I(f[i++]); v.AirWarn = f[i++] == "1"; v.OilTemp = I(f[i++]); v.WaterTemp = I(f[i++]);
            v.TruckDmg = I(f[i++]); v.TrailerDmg = I(f[i++]);
            v.Cargo = f[i++]; v.CargoMass = f[i++]; v.CargoDmg = I(f[i++]); v.Odometer = I(f[i++]);
            return v;
        }

        // ---- jezyk: pliki lang\<kod>.txt obok programu, wybrany kod zapisany w lang.cfg ----
        static string appDir = "";

        public static void InitLang(string dir)
        {
            appDir = dir;
            string code = "pl";
            try
            {
                string cfg = System.IO.Path.Combine(dir, "lang.cfg");
                if (System.IO.File.Exists(cfg))
                    using (var r = new System.IO.StreamReader(cfg)) { string s = r.ReadLine(); if (s != null && s.Trim().Length > 0) code = s.Trim(); }
            }
            catch (Exception) { }
            Lang.Load(System.IO.Path.Combine(dir, "lang"), code);
        }

        // linia L|<kod> od serwera: przelacz jezyk i zapamietaj go na nastepne uruchomienie
        static void SetLang(string code)
        {
            if (code == null || code.Length == 0 || code == Lang.Code) return;
            Lang.Load(System.IO.Path.Combine(appDir, "lang"), code);
            try
            {
                using (var w = new System.IO.StreamWriter(System.IO.Path.Combine(appDir, "lang.cfg"), false)) w.WriteLine(Lang.Code);
            }
            catch (Exception) { }
        }

        public static void OnConnected()
        {
            lock (Sync) { Roads = new List<Road>(); Labels = new List<MapLabel>(); Route = new P2[0]; Tele = null; World = ""; Connected = true; }
        }

        public static void Handle(string line)
        {
            if (line.Length == 0) return;
            string[] f = line.Split('|');
            switch (f[0])
            {
                case "T":
                    if (f.Length < 17) return;
                    var t = new Telemetry();
                    t.Speed = F(f[1]); t.Limit = I(f[2]); t.Gear = I(f[3]); t.Rpm = I(f[4]);
                    t.Fuel = F(f[5]); t.FuelCap = F(f[6]); t.X = F(f[7]); t.Y = F(f[8]); t.Heading = F(f[9]);
                    t.DistRemain = F(f[10]); t.Eta = F(f[11]); t.NextDist = F(f[12]);
                    t.NextType = f[13]; t.NextText = f[14]; t.Street = f[15]; t.RouteIdx = I(f[16]);
                    t.GameMinutes = f.Length > 17 ? long.Parse(f[17]) : -1;
                    t.Lanes = f.Length > 18 ? ParseLanes(f[18]) : null;
                    t.Scale = f.Length > 19 ? Math.Max(1f, F(f[19])) : 1f;
                    t.Stamp = Environment.TickCount;
                    lock (Sync) Tele = t;
                    break;
                case "M":
                {
                    var r = new Road(ParsePoly(f[1]));
                    lock (Sync) { var n = new List<Road>(Roads); n.Add(r); Roads = n; }   // nowa lista: rysowanie moze wlasnie przegladac stara
                    break;
                }
                case "P":
                {
                    var l = new MapLabel(); l.Pos = new P2(F(f[1]), F(f[2])); l.Text = f[3];
                    lock (Sync) { var n = new List<MapLabel>(Labels); n.Add(l); Labels = n; }
                    break;
                }
                case "R":
                {
                    P2[] r = ParsePoly(f[1]);
                    lock (Sync) Route = r;
                    break;
                }
                case "R0":                         // nowa (pusta) trasa
                    lock (Sync) { RouteBuild = new List<P2>(); Route = new P2[0]; }
                    break;
                case "R+":                         // dopisz punkty trasy
                {
                    P2[] add = ParsePoly(f[1]);
                    lock (Sync)
                    {
                        if (RouteBuild == null) RouteBuild = new List<P2>();
                        RouteBuild.AddRange(add);
                        Route = RouteBuild.ToArray();
                    }
                    break;
                }
                case "Q":
                    QuitRequested = true;
                    break;
                case "W":
                    World = f[1];
                    break;
                case "L":                          // jezyk interfejsu wybrany w programie na PC
                    if (f.Length > 1) SetLang(f[1].Trim());
                    break;
                case "V":                          // lektor: numery nagran
                    Speaker.Say(f[1]);
                    break;
                case "VS":
                    if (f.Length >= 31) Veh = ParseVehicle(f);
                    break;
                case "I":                          // I|termin_min|odpoczynek_min|zarobek|ladunek|kg|spalanie_l_km|zasieg_km|tempomat|tempomat_kmh|ostrzezenia|zlecenie
                    if (f.Length >= 12)
                    {
                        var inf = new InfoData();
                        inf.DeliveryMin = I(f[1]); inf.RestMin = I(f[2]);
                        try { inf.Income = long.Parse(f[3]); } catch (Exception) { }
                        inf.Cargo = f[4]; inf.CargoKg = F(f[5]); inf.FuelAvg = F(f[6]); inf.FuelRange = F(f[7]);
                        inf.Cruise = f[8] == "1"; inf.CruiseKmh = I(f[9]); inf.Warn = f[10]; inf.OnJob = f[11] == "1";
                        Info = inf;
                    }
                    break;
                case "EN":
                    EnterHint = f.Length > 1 && f[1] == "1";
                    break;
                case "EV":                         // EV|rodzaj|parametry...
                    if (f.Length >= 2)
                    {
                        var ev = new GameEvent();
                        ev.Kind = f[1]; ev.Tick = Environment.TickCount;
                        ev.P = new string[f.Length - 2];
                        Array.Copy(f, 2, ev.P, 0, ev.P.Length);
                        lock (Sync) Events.Add(ev);
                        try { if (!Speaker.Muted) Speaker.Say("ding"); } catch (Exception) { }
                    }
                    break;
                case "KB":
                {
                    var k = new Dictionary<string, bool>();
                    foreach (string a in f[1].Split(',')) if (a.Length > 0) k[a] = true;
                    Keys = k;
                    break;
                }
                case "LC": Countries = ParseItems(f[1]); break;
                case "LT": CitiesOf = f[1]; Cities = ParseItems(f[2]); break;
                case "LF": CompaniesOf = f[1]; Companies = ParseItems(f[2]); break;
            }
        }
    }
}
