// Dane z gry poza trasa: termin dostawy, odpoczynek, ladunek i zarobek, spalanie i zasieg, tempomat,
// ostrzezenia z deski, zdarzenia (mandat, bramka, prom, pociag, tankowanie) i przycisk Enter (aktywacja w grze).
using System;
using System.Collections.Generic;
using System.Drawing;

namespace EtsNavi
{
    // linia I| z serwera (~3 razy na s)
    public class InfoData
    {
        public int DeliveryMin = -1, RestMin = -1, CruiseKmh;
        public long Income;
        public string Cargo = "", Warn = "";
        public float CargoKg, FuelAvg, FuelRange;
        public bool Cruise, OnJob;
    }

    // linia EV| z serwera: zdarzenie do pokazania na banerze
    public class GameEvent
    {
        public string Kind;
        public string[] P;
        public int Tick;
    }

    public partial class MainForm
    {
        readonly SolidBrush bWarn = new SolidBrush(Color.FromArgb(170, 30, 30));
        readonly SolidBrush bEvent = new SolidBrush(Color.FromArgb(24, 58, 118));
        readonly SolidBrush bOk = new SolidBrush(Color.FromArgb(70, 200, 110));
        readonly SolidBrush bAmber = new SolidBrush(Color.FromArgb(250, 190, 70));
        readonly Font fInfo = new Font("Tahoma", 10, FontStyle.Bold);
        readonly Font fInfoSmall = new Font("Tahoma", 8, FontStyle.Regular);
        Rectangle enterRect = Rectangle.Empty;
        int stoppedSince = -1;
        string lastWarn = "";

        static string Dur(int min)
        {
            if (min < 60) return Lang.F("unit.min", min);
            if (min < 48 * 60) return Lang.F("unit.hmin", min / 60, min % 60);
            return Lang.F("unit.dh", min / 1440, (min % 1440) / 60);
        }

        static string Money(long v)
        {
            string s = v.ToString();
            for (int i = s.Length - 3; i > 0; i -= 3) s = s.Insert(i, " ");
            return Lang.F("unit.eur", s);
        }

        static string Num1(float v)
        {
            return v.ToString("0.0").Replace(".", Lang.T("num.dec")).Replace(",", Lang.T("num.dec"));
        }

        // informacje do gornego paska: pary (tekst glowny, tekst dodatkowy, kolor glownego)
        List<string[]> InfoItems(Telemetry t)
        {
            var l = new List<string[]>();
            InfoData i = State.Info;
            if (i == null) return l;
            if (i.OnJob && i.DeliveryMin > 0)
            {
                int eta = t.Eta > 0 ? (int)(t.Eta / 60) : -1;
                string extra = "", col = "w";
                if (eta >= 0)
                {
                    int margin = i.DeliveryMin - eta;
                    if (margin >= 0) { extra = Lang.F("info.on_time", Dur(margin)); col = "g"; }
                    else { extra = Lang.F("info.late", Dur(-margin)); col = "r"; }
                }
                l.Add(new[] { Lang.F("info.deadline", Dur(i.DeliveryMin)), extra, col });
            }
            if (i.RestMin >= 0)
                l.Add(new[] { Lang.F("info.rest", Dur(i.RestMin)), i.RestMin < 60 ? Lang.T("info.rest_soon") : "", i.RestMin < 60 ? "a" : "w" });
            if (i.OnJob && i.Cargo.Length > 0)
                l.Add(new[] { i.Cargo + (i.CargoKg > 0 ? ", " + Lang.F("unit.t", Num1(i.CargoKg / 1000f)) : ""), i.Income > 0 ? Lang.F("info.income", Money(i.Income)) : "", "w" });
            if (i.FuelRange > 0)
                l.Add(new[] { Lang.F("info.range", (int)i.FuelRange), i.FuelAvg > 0 ? Lang.F("info.avg", Num1(i.FuelAvg * 100)) : "", "w" });
            return l;
        }

        SolidBrush ColorOf(string c) { return c == "g" ? bOk : c == "r" ? bRed : c == "a" ? bAmber : bWhite; }

        // gorny pasek bez manewru (swobodna jazda) albo z dalekim manewrem: informacje na zmiane co 4 s
        bool DrawTopInfo(Graphics g, Telemetry t)
        {
            var items = InfoItems(t);
            int slot = (Environment.TickCount & int.MaxValue) / 4000;
            if (t.NextType.Length == 0)
            {
                if (items.Count == 0) return false;
                DrawManeuver(g, "S", 4, 0);
                string[] it = items[slot % items.Count];
                g.DrawString(FitText(g, it[0], fMid, W - TopH - 70), fMid, ColorOf(it[2]), TopH + 16, 6);
                if (it[1].Length > 0) g.DrawString(FitText(g, it[1], fInfoSmall, W - TopH - 70), fInfoSmall, bGray, TopH + 16, 30);
                return true;
            }
            return false;
        }

        // drugi wiersz gornego paska przy dalekim manewrze (powyzej 5 km wg GPS-u gry): manewr i informacje na zmiane
        string TopSecondLine(Telemetry t, out SolidBrush brush)
        {
            brush = bWhite;
            if (t.NextType == "F" || t.NextDist * t.Scale < 5000) return t.NextText;
            var items = InfoItems(t);
            if (items.Count == 0) return t.NextText;
            int slot = (Environment.TickCount & int.MaxValue) / 4000 % (items.Count + 1);
            if (slot == 0) return t.NextText;
            string[] it = items[slot - 1];
            brush = ColorOf(it[2]);
            return it[1].Length > 0 ? it[0] + ", " + it[1] : it[0];
        }

        // tempomat: zamiast "km/h" w okienku predkosci
        void DrawCruise(Graphics g, Rectangle sp)
        {
            InfoData i = State.Info;
            if (i == null || !i.Cruise || i.CruiseKmh <= 0) { g.DrawString(Lang.T("unit.kmh"), fSmall, bGray, sp.X + 34, sp.Y + 40); return; }
            string s = Lang.F("cruise.box", i.CruiseKmh);
            SizeF sz = g.MeasureString(s, fSmall);
            g.DrawString(s, fSmall, bOk, sp.X + (sp.Width - sz.Width) / 2, sp.Y + 40);
        }

        // ostrzezenia z deski (czerwony pasek pod gornym) i banery zdarzen; sygnal dzwiekowy przy nowym
        void DrawAlerts(Graphics g)
        {
            int y = TopH + 2;
            InfoData i = State.Info;
            string warn = i == null ? "" : i.Warn;
            if (warn.Length > 0)
            {
                var names = new List<string>();
                foreach (char c in warn) names.Add(Lang.T("warn." + c));
                if (warn.Length > lastWarn.Length || (warn != lastWarn && warn.Length == lastWarn.Length)) Chime();
                var r = new Rectangle(70, y, W - 140, 22);
                g.FillRectangle(bWarn, r);
                g.DrawString(FitText(g, string.Join(", ", names.ToArray()), fInfo, r.Width - 12), fInfo, bWhite, r.X + 6, r.Y + 3);
                y += 24;
            }
            lastWarn = warn;

            GameEvent ev = null;
            lock (State.Sync)
            {
                while (State.Events.Count > 0 && Environment.TickCount - State.Events[0].Tick > 8000) State.Events.RemoveAt(0);
                if (State.Events.Count > 0) ev = State.Events[0];
            }
            if (ev == null) return;
            string text = EventText(ev);
            if (text.Length == 0) return;
            var b = new Rectangle(40, y, W - 80, 28);
            g.FillRectangle(ev.Kind == "fine" ? bWarn : bEvent, b);
            g.DrawRectangle(pWhite2, b);
            g.DrawString(FitText(g, text, fInfo, b.Width - 14), fInfo, bWhite, b.X + 7, b.Y + 6);
        }

        static long ParseLong(string s)
        {
            try { return long.Parse(s); } catch (Exception) { return 0; }
        }

        static string P(GameEvent e, int i) { return e.P.Length > i ? e.P[i] : ""; }

        string EventText(GameEvent e)
        {
            long amount;
            switch (e.Kind)
            {
                case "fine":
                    amount = ParseLong(P(e, 0));
                    return Lang.F("ev.fine", Money(amount), Lang.T("off." + P(e, 1)));
                case "toll": amount = ParseLong(P(e, 0)); return Lang.F("ev.toll", Money(amount));
                case "ferry": amount = ParseLong(P(e, 2)); return Lang.F("ev.ferry", P(e, 0), P(e, 1), Money(amount));
                case "train": amount = ParseLong(P(e, 2)); return Lang.F("ev.train", P(e, 0), P(e, 1), Money(amount));
                case "refuel": return Lang.F("ev.refuel", P(e, 0));
            }
            return "";
        }

        void Chime()
        {
            try { if (!Speaker.Muted) Speaker.Say("ding"); } catch (Exception) { }
        }

        // Enter (aktywacja w grze): przycisk, gdy ciezarowka stoi przy bramce, porcie, stacji kolejowej albo paliw (wie to serwer)
        void DrawEnterButton(Graphics g, Telemetry t)
        {
            enterRect = Rectangle.Empty;
            bool can = State.Keys.ContainsKey("activate") && State.EnterHint;
            int now = Environment.TickCount;
            if (!can || t.Speed > 2) { stoppedSince = -1; return; }
            if (stoppedSince < 0) stoppedSince = now;
            if (now - stoppedSince < 1500) return;
            int y = H - BottomH - 62 - 40;
            enterRect = new Rectangle(W - 110, y, 104, 34);
            g.FillRectangle(bEvent, enterRect);
            g.DrawRectangle(pWhite2, enterRect);
            string s = Lang.T("btn.enter");
            SizeF sz = g.MeasureString(s, fMid);
            g.DrawString(s, fMid, bWhite, enterRect.X + (enterRect.Width - sz.Width) / 2, enterRect.Y + (enterRect.Height - sz.Height) / 2);
        }

        bool TapEnter(int x, int y)
        {
            if (!enterRect.Contains(x, y)) return false;
            net.Send("C|activate");
            return true;
        }
    }

}
