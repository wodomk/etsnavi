using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EtsNavi
{
    public delegate void TapHandler();
    public delegate void IconPainter(Graphics g, Rectangle r);

    public class Btn
    {
        public Rectangle R;
        public string Text, Sub;
        public bool On, Enabled = true, Big, Row;
        public TapHandler Tap;
        public IconPainter Icon;
    }

    enum Screen { Map, Menu, Vehicle, Vehicle2, Info, Countries, Cities, Companies, Settings }

    // Ekrany menu w stylu inspirowanym AutoMapa: jasnoniebieskie tlo, jasny naglowek z tytulem,
    // ciemny pasek dolny z "X" (wroc) i "▶" (dalej), kafelki z ikonami, animacja otwierania.
    public partial class MainForm
    {
        Screen screen = Screen.Map;
        readonly List<Btn> btns = new List<Btn>();
        int listPage, animStart;
        string pickedCountry = "", pickedCity = "", pickedCityName = "";
        bool manualDest;
        int flashTick; string flashAction = "";
        public bool Show3D = true, ShowFps = false;

        const int HeadH = 30, FootH = 36, MenuBtnW = 64;
        TapHandler footBack, footNext;
        string footPage;

        readonly SolidBrush bInk = new SolidBrush(Color.FromArgb(18, 30, 62));       // tekst na jasnym
        readonly SolidBrush bInkDim = new SolidBrush(Color.FromArgb(90, 105, 130));
        readonly SolidBrush bTitle = new SolidBrush(Color.FromArgb(30, 84, 168));
        readonly SolidBrush bFlash = new SolidBrush(Color.FromArgb(255, 220, 90));
        readonly SolidBrush bWarnInk = new SolidBrush(Color.FromArgb(200, 30, 20));
        readonly Pen pTile = new Pen(Color.FromArgb(225, 236, 248), 1);
        readonly Pen pTileDark = new Pen(Color.FromArgb(70, 105, 150), 1);
        readonly Pen pInk2 = new Pen(Color.FromArgb(18, 30, 62), 2);
        readonly Pen pInk3 = new Pen(Color.FromArgb(18, 30, 62), 3);
        readonly Pen pWhite3 = new Pen(Color.White, 3);
        readonly Dictionary<int, SolidBrush> gradCache = new Dictionary<int, SolidBrush>();

        // ---------------- gradient pionowy (pasami: CF nie ma pedzli gradientowych) ----------------
        void Grad(Graphics g, Rectangle r, Color a, Color b)
        {
            int bands = Math.Max(1, Math.Min(12, r.Height / 3));
            for (int i = 0; i < bands; i++)
            {
                int y0 = r.Y + r.Height * i / bands, y1 = r.Y + r.Height * (i + 1) / bands;
                int k = bands == 1 ? 0 : i * 255 / (bands - 1);
                int cr = a.R + (b.R - a.R) * k / 255, cg = a.G + (b.G - a.G) * k / 255, cb = a.B + (b.B - a.B) * k / 255;
                int key = (cr << 16) | (cg << 8) | cb;
                SolidBrush br;
                if (!gradCache.TryGetValue(key, out br)) { br = new SolidBrush(Color.FromArgb(cr, cg, cb)); gradCache[key] = br; }
                g.FillRectangle(br, r.X, y0, r.Width, y1 - y0);
            }
        }

        // ---------------- obsluga dotyku ----------------

        bool UiTap(int x, int y)
        {
            if (y >= H - FootH)
            {
                if (x < 70 && footBack != null) { footBack(); return true; }
                if (x > W - 70 && footNext != null) { footNext(); return true; }
            }
            foreach (Btn b in btns)
                if (b.R.Contains(x, y) && b.Enabled && b.Tap != null) { b.Tap(); return true; }
            return false;
        }

        void Go(Screen s) { screen = s; listPage = 0; animStart = Environment.TickCount; }

        void Cmd(string action)
        {
            net.Send("C|" + action);
            flashAction = action; flashTick = Environment.TickCount;
        }

        // ---------------- rysowanie ----------------

        void DrawUi(Graphics g, Telemetry t)
        {
            btns.Clear();
            footBack = null; footNext = null; footPage = null;
            Grad(g, new Rectangle(0, 0, W, H), Color.FromArgb(132, 170, 212), Color.FromArgb(82, 122, 176));
            switch (screen)
            {
                case Screen.Menu: DrawMenu(g); break;
                case Screen.Vehicle: DrawVehicle(g, 0); break;
                case Screen.Vehicle2: DrawVehicle(g, 1); break;
                case Screen.Info: DrawInfo(g); break;
                case Screen.Countries: DrawList(g, Lang.T("dest.country"), State.Countries, PickCountry, null); break;
                case Screen.Cities: DrawList(g, Lang.T("dest.city"), State.CitiesOf == pickedCountry ? State.Cities : null, PickCity, null); break;
                case Screen.Companies:
                    DrawList(g, Lang.F("dest.in", pickedCityName), State.CompaniesOf == pickedCity ? State.Companies : null, PickCompany, Lang.T("dest.center"));
                    break;
                case Screen.Settings: DrawSettings(g); break;
            }
            // animacja otwierania: kafelki "wyrastaja" ze srodka przez ~180 ms
            float p = Math.Min(1f, (Environment.TickCount - animStart) / 180f);
            p = 1 - (1 - p) * (1 - p);
            foreach (Btn b in btns) DrawBtn(g, b, p);
            DrawFoot(g);
        }

        void Header(string title, TapHandler back) { headTitle = title; footBack = back; }
        string headTitle = "";

        void DrawHead(Graphics g, string title, string page)
        {
            Grad(g, new Rectangle(0, 0, W, HeadH), Color.FromArgb(232, 240, 248), Color.FromArgb(178, 202, 228));
            g.DrawLine(pTileDark, 0, HeadH - 1, W, HeadH - 1);
            g.DrawString(title, fMid, bTitle, title == Lang.T("menu.title") && Gfx.Has("logo_s") ? 38 : 10, 6);
            if (page != null)
            {
                SizeF s = g.MeasureString(page, fMid);
                g.DrawString(page, fMid, bTitle, W - s.Width - 10, 6);
            }
        }

        void DrawFoot(Graphics g)
        {
            int y = H - FootH;
            Grad(g, new Rectangle(0, y, W, FootH), Color.FromArgb(46, 88, 160), Color.FromArgb(18, 44, 104));
            if (footBack != null)
            {
                var r = new Rectangle(4, y + 3, 60, FootH - 6);
                Grad(g, r, Color.FromArgb(70, 110, 180), Color.FromArgb(28, 58, 120));
                g.DrawRectangle(pBox, r);
                int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                g.DrawLine(pWhite3, cx - 8, cy - 8, cx + 8, cy + 8);
                g.DrawLine(pWhite3, cx - 8, cy + 8, cx + 8, cy - 8);
            }
            if (footNext != null)
            {
                var r = new Rectangle(W - 64, y + 3, 60, FootH - 6);
                Grad(g, r, Color.FromArgb(70, 110, 180), Color.FromArgb(28, 58, 120));
                g.DrawRectangle(pBox, r);
                int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                g.FillPolygon(bWhite, new Point[] { new Point(cx - 7, cy - 10), new Point(cx + 9, cy), new Point(cx - 7, cy + 10) });
            }
        }

        Btn Add(Rectangle r, string text, string sub, bool on, TapHandler tap)
        {
            var b = new Btn(); b.R = r; b.Text = text; b.Sub = sub; b.On = on; b.Tap = tap;
            btns.Add(b);
            return b;
        }

        void DrawBtn(Graphics g, Btn b, float anim)
        {
            Rectangle r = b.R;
            if (anim < 1)
            {
                int dw = (int)(r.Width * (1 - anim) * 0.35f), dh = (int)(r.Height * (1 - anim) * 0.35f);
                r = new Rectangle(r.X + dw, r.Y + dh, r.Width - 2 * dw, r.Height - 2 * dh);
            }
            if (b.Text == "UP" || b.Text == "DN")
            {
                Grad(g, r, Color.FromArgb(70, 110, 180), Color.FromArgb(28, 58, 120));
                g.DrawRectangle(pBox, r);
                int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = b.Text == "UP" ? -1 : 1;
                g.FillPolygon(b.Enabled ? bWhite : bGray, new Point[] {
                    new Point(cx, cy + s * 12), new Point(cx - 14, cy - s * 10), new Point(cx + 14, cy - s * 10) });
                return;
            }
            if (!b.Enabled) Grad(g, r, Color.FromArgb(150, 165, 185), Color.FromArgb(118, 132, 155));
            else if (b.On) Grad(g, r, Color.FromArgb(150, 220, 160), Color.FromArgb(70, 165, 100));
            else Grad(g, r, Color.FromArgb(205, 224, 244), Color.FromArgb(146, 182, 220));
            g.DrawRectangle(pTileDark, r);
            g.DrawLine(pTile, r.X + 1, r.Y + 1, r.Right - 2, r.Y + 1);
            if (anim < 0.6f) return;

            SolidBrush ink = b.Enabled ? bInk : bInkDim;
            Font f = b.Big ? fMid : fMid;
            if (b.Row)
            {
                // wiersz listy: flaga mety + nazwa
                DrawFlag(g, r.X + 10, r.Y + r.Height / 2 - 7, 3);
                g.DrawString(b.Text, fMid, ink, new RectangleF(r.X + 32, r.Y + (r.Height - 18) / 2, r.Width - 36, 20));
                return;
            }
            int top = r.Y;
            if (b.Icon != null)
            {
                var ir = new Rectangle(r.X + r.Width / 2 - 20, r.Y + 6, 40, 40);
                b.Icon(g, ir);
                top = ir.Bottom - 2;
                SizeF sz = g.MeasureString(b.Text, f);
                g.DrawString(b.Text, f, ink, r.X + (r.Width - sz.Width) / 2, top + 2);
                if (b.Sub != null)
                {
                    SizeF ss = g.MeasureString(b.Sub, fSmall);
                    g.DrawString(b.Sub, fSmall, bInkDim, r.X + (r.Width - ss.Width) / 2, top + 2 + sz.Height);
                }
                return;
            }
            SizeF s1 = g.MeasureString(b.Text, f);
            float ty = r.Y + (r.Height - s1.Height) / 2 - (b.Sub != null ? 7 : 0);
            g.DrawString(b.Text, f, ink, r.X + (r.Width - s1.Width) / 2, ty);
            if (b.Sub != null)
            {
                SizeF ss = g.MeasureString(b.Sub, fSmall);
                g.DrawString(b.Sub, fSmall, b.Enabled ? bInkDim : bInkDim, r.X + (r.Width - ss.Width) / 2, ty + s1.Height);
            }
        }

        // ---------------- ikony (rysowane wektorowo) ----------------

        void IconTruck(Graphics g, Rectangle r)
        {
            int x = r.X, y = r.Y + 8;
            Grad(g, new Rectangle(x + 2, y + 4, 22, 18), Color.FromArgb(240, 245, 250), Color.FromArgb(170, 190, 215));   // naczepa
            g.DrawRectangle(pInk2, x + 2, y + 4, 22, 18);
            Grad(g, new Rectangle(x + 26, y + 8, 12, 14), Color.FromArgb(80, 150, 230), Color.FromArgb(30, 80, 170));      // kabina
            g.DrawRectangle(pInk2, x + 26, y + 8, 12, 14);
            g.FillEllipse(bInk, x + 6, y + 20, 8, 8); g.FillEllipse(bInk, x + 28, y + 20, 8, 8);
        }

        void IconGauge(Graphics g, Rectangle r)
        {
            g.FillEllipse(bWhite, r.X + 4, r.Y + 4, 32, 32);
            g.DrawEllipse(pInk3, r.X + 4, r.Y + 4, 32, 32);
            g.FillRectangle(bFuel, r.X + 10, r.Y + 26, 6, 4); g.FillRectangle(bFuelLow, r.X + 24, r.Y + 26, 6, 4);
            g.DrawLine(pInk3, r.X + 20, r.Y + 20, r.X + 28, r.Y + 11);
        }

        void IconFlag(Graphics g, Rectangle r) { DrawFlag(g, r.X + 10, r.Y + 6, 6); }

        void IconWrench(Graphics g, Rectangle r)
        {
            g.DrawLine(new Pen(Color.FromArgb(120, 130, 145), 6), r.X + 10, r.Y + 32, r.X + 28, r.Y + 12);
            g.FillEllipse(new SolidBrush(Color.FromArgb(120, 130, 145)), r.X + 22, r.Y + 4, 14, 14);
            g.FillEllipse(bWhite, r.X + 27, r.Y + 7, 6, 6);
            g.FillRectangle(bFuelLow, r.X + 6, r.Y + 28, 8, 8);
        }

        void IconSpeaker(Graphics g, Rectangle r)
        {
            g.FillRectangle(bInk, r.X + 6, r.Y + 14, 8, 12);
            g.FillPolygon(bInk, new Point[] { new Point(r.X + 14, r.Y + 14), new Point(r.X + 24, r.Y + 6), new Point(r.X + 24, r.Y + 34), new Point(r.X + 14, r.Y + 26) });
            if (Speaker.Muted) { g.DrawLine(new Pen(Color.FromArgb(200, 30, 20), 3), r.X + 28, r.Y + 12, r.X + 38, r.Y + 28); g.DrawLine(new Pen(Color.FromArgb(200, 30, 20), 3), r.X + 28, r.Y + 28, r.X + 38, r.Y + 12); }
            else
            {
                g.DrawLines(pInk2, new Point[] { new Point(r.X + 28, r.Y + 13), new Point(r.X + 31, r.Y + 20), new Point(r.X + 28, r.Y + 27) });
                g.DrawLines(pInk2, new Point[] { new Point(r.X + 32, r.Y + 8), new Point(r.X + 37, r.Y + 20), new Point(r.X + 32, r.Y + 32) });
            }
        }

        void IconMap(Graphics g, Rectangle r)
        {
            g.FillPolygon(bTruck, new Point[] { new Point(r.X + 20, r.Y + 4), new Point(r.X + 34, r.Y + 34), new Point(r.X + 20, r.Y + 26), new Point(r.X + 6, r.Y + 34) });
            g.DrawPolygon(pInk2, new Point[] { new Point(r.X + 20, r.Y + 4), new Point(r.X + 34, r.Y + 34), new Point(r.X + 20, r.Y + 26), new Point(r.X + 6, r.Y + 34) });
        }

        // ---------------- menu glowne ----------------

        void DrawMenu(Graphics g)
        {
            DrawHead(g, Lang.T("menu.title"), null);
            if (Gfx.Draw(g, "logo_s", 8, (HeadH - 24) / 2)) { }      // logo przy tytule menu
            footBack = delegate { Go(Screen.Map); };
            int gap = 6, cw = (W - 4 * gap) / 3, ch = (H - HeadH - FootH - 3 * gap) / 2;
            Func<int, int, Rectangle> cell = (c, r) => new Rectangle(gap + c * (cw + gap), HeadH + gap + r * (ch + gap), cw, ch);
            Btn b;
            b = Add(cell(0, 0), Lang.T("menu.vehicle"), Lang.T("menu.vehicle.sub"), false, delegate { Go(Screen.Vehicle); }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, "menu_truck", rr.X - 2, rr.Y - 2)) IconTruck(gg, rr); };
            b = Add(cell(1, 0), Lang.T("menu.info"), Lang.T("menu.info.sub"), false, delegate { Go(Screen.Info); }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, "menu_gauge", rr.X - 2, rr.Y - 2)) IconGauge(gg, rr); };
            // podpis = aktualny cel (zlecenie albo wybrany recznie); dolny pasek mapy pokazuje cel w polu Street
            Telemetry tel = State.Tele;
            string curDest = tel != null && tel.Street.Length > 0 ? tel.Street : null;
            string sub = curDest == null ? Lang.T("menu.dest.pick") : manualDest ? curDest : Lang.F("menu.dest.job", curDest);
            if (sub.Length > 26) sub = sub.Substring(0, 24) + "...";
            b = Add(cell(2, 0), Lang.T("menu.dest"), sub, curDest != null, delegate { net.Send("Q|countries"); Go(Screen.Countries); }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, "menu_flag", rr.X - 2, rr.Y - 2)) IconFlag(gg, rr); };
            b = Add(cell(0, 1), Lang.T("menu.settings"), Lang.T("menu.settings.sub"), false, delegate { Go(Screen.Settings); }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, "menu_wrench", rr.X - 2, rr.Y - 2)) IconWrench(gg, rr); };
            b = Add(cell(1, 1), Lang.T("menu.voice"), Speaker.Muted ? Lang.T("voice.off") : Lang.T("voice.on"), !Speaker.Muted, delegate { Speaker.Muted = !Speaker.Muted; }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, Speaker.Muted ? "menu_speaker_off" : "menu_speaker", rr.X - 2, rr.Y - 2)) IconSpeaker(gg, rr); };
            b = Add(cell(2, 1), Lang.T("menu.map"), Lang.T("menu.map.sub"), false, delegate { Go(Screen.Map); }); b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, "menu_map", rr.X - 2, rr.Y - 2)) IconMap(gg, rr); };
        }

        // ---------------- pojazd: przelaczniki ----------------

        void DrawVehicle(Graphics g, int page)
        {
            DrawHead(g, Lang.T("veh.title"), (page + 1) + "/2");
            footBack = page == 0 ? (TapHandler)delegate { Go(Screen.Menu); } : delegate { Go(Screen.Vehicle); };
            if (page == 0) footNext = delegate { Go(Screen.Vehicle2); };
            Vehicle v = State.Veh ?? new Vehicle();
            var items = new List<object[]>();
            if (page == 0)
            {
                items.Add(new object[] { Lang.T("veh.lights"), "light", v.Low || v.Parking, v.Low ? Lang.T("veh.lights.low") : v.Parking ? Lang.T("veh.lights.park") : null });
                items.Add(new object[] { Lang.T("veh.high"), "hblight", v.High, null });
                items.Add(new object[] { Lang.T("veh.beacon"), "beacon", v.Beacon, null });
                items.Add(new object[] { Lang.T("veh.hazard"), "flasher4way", v.Hazard, null });
                items.Add(new object[] { Lang.T("veh.wipers"), "wipers", v.Wipers, null });
                items.Add(new object[] { Lang.T("veh.cruise"), "cruiectrl", v.Cruise, v.Cruise ? Lang.F("unit.speed", v.CruiseKmh) : null });
                items.Add(new object[] { Lang.T("veh.retarder.down"), "retarderdown", v.Retarder > 0, v.Retarder + "/" + v.RetarderMax });
                items.Add(new object[] { Lang.T("veh.retarder.up"), "retarderup", v.Retarder > 0, v.Retarder + "/" + v.RetarderMax });
                items.Add(new object[] { Lang.T("veh.parkbrake"), "parkingbrake", v.ParkBrake, null });
                items.Add(new object[] { Lang.T("veh.engine"), "engine", v.Engine, null });
                items.Add(new object[] { Lang.T("veh.difflock"), "diflock", v.DiffLock, null });
                items.Add(new object[] { Lang.T("veh.liftaxle"), "liftaxle", v.LiftAxle, null });
            }
            else
            {
                items.Add(new object[] { Lang.T("veh.motorbrake"), "motorbrake", v.MotorBrake, null });
                items.Add(new object[] { Lang.T("veh.horn"), "horn", false, null });
                items.Add(new object[] { Lang.T("veh.flash"), "lighthorn", false, null });
                items.Add(new object[] { Lang.T("veh.cruise.down"), "cruiectrldec", v.Cruise, v.Cruise ? Lang.F("unit.speed", v.CruiseKmh) : null });
                items.Add(new object[] { Lang.T("veh.cruise.up"), "cruiectrlinc", v.Cruise, v.Cruise ? Lang.F("unit.speed", v.CruiseKmh) : null });
                items.Add(new object[] { Lang.T("veh.quicksave"), "quicksave", false, null });
                items.Add(new object[] { Lang.T("veh.screenshot"), "screenshot", false, null });
            }
            int cols = 4, gap = 6, bw = (W - gap * (cols + 1)) / cols, bh = (H - HeadH - FootH - gap * 4) / 3;
            for (int i = 0; i < items.Count; i++)
            {
                object[] it = items[i];
                string action = (string)it[1];
                int c = i % cols, r = i / cols;
                var rect = new Rectangle(gap + c * (bw + gap), HeadH + gap + r * (bh + gap), bw, bh);
                bool has = State.Keys.ContainsKey(action);
                string act = action;
                Btn b = Add(rect, (string)it[0], has ? (string)it[3] : Lang.T("veh.nokey"), (bool)it[2], delegate { Cmd(act); });
                b.Enabled = has;
                if (action == flashAction && Environment.TickCount - flashTick < 250) b.On = !b.On;   // mrugniecie po dotknieciu
            }
        }

        // ---------------- stan pojazdu ----------------

        void DrawInfo(Graphics g)
        {
            DrawHead(g, Lang.T("info.title"), null);
            footBack = delegate { Go(Screen.Menu); };
            var panel = new Rectangle(6, HeadH + 6, W - 12, H - HeadH - FootH - 12);
            Grad(g, panel, Color.FromArgb(228, 238, 248), Color.FromArgb(190, 210, 232));
            g.DrawRectangle(pTileDark, panel);
            Vehicle v = State.Veh;
            if (v == null) { g.DrawString(Lang.T("info.nodata"), fMid, bInk, 20, HeadH + 20); return; }
            int x = 16, y = HeadH + 12, lh = 21;
            Bar(g, x, y, Lang.T("info.fuel"), v.Fuel, v.FuelCap, Lang.F("info.fuel.val", v.Fuel, v.FuelCap, v.Range)); y += lh + 4;
            if (v.AdBlueCap > 0) { Bar(g, x, y, Lang.T("info.adblue"), v.AdBlue, v.AdBlueCap, Lang.F("info.adblue.val", v.AdBlue, v.AdBlueCap)); y += lh + 4; }
            Line(g, x, ref y, lh, Lang.T("info.air"), Lang.F("info.air.val", v.Air), v.AirWarn);
            Line(g, x, ref y, lh, Lang.T("info.temps"), Lang.F("info.temps.val", v.OilTemp, v.WaterTemp), false);
            Line(g, x, ref y, lh, Lang.T("info.damage"), Lang.F("info.damage.truck", v.TruckDmg) + (v.TrailerDmg >= 0 ? "   " + Lang.F("info.damage.trailer", v.TrailerDmg) : ""), v.TruckDmg >= 10);
            if (v.Cargo.Length > 0) Line(g, x, ref y, lh, Lang.T("info.cargo"), Lang.F("info.cargo.val", v.Cargo, v.CargoMass, v.CargoDmg), v.CargoDmg >= 5);
            Line(g, x, ref y, lh, Lang.T("info.odo"), Lang.F("unit.km", v.Odometer.ToString("N0")), false);
        }

        void Bar(Graphics g, int x, int y, string label, int val, int max, string text)
        {
            g.DrawString(label, fMid, bInkDim, x, y);
            int bx = x + 110, bw = W - bx - 18;
            g.FillRectangle(bInk, bx, y + 2, bw, 18);
            float frac = max > 0 ? Math.Min(1f, (float)val / max) : 0;
            g.FillRectangle(frac < 0.15f ? bFuelLow : bFuel, bx, y + 2, (int)(bw * frac), 18);
            g.DrawString(text, fSmall, bWhite, bx + 6, y + 4);
        }

        void Line(Graphics g, int x, ref int y, int lh, string label, string text, bool warn)
        {
            g.DrawString(label, fMid, bInkDim, x, y);
            g.DrawString(text, fMid, warn ? bWarnInk : bInk, x + 110, y);
            y += lh;
        }

        // ---------------- wybor celu ----------------

        delegate void PickHandler(Item it);

        void DrawList(Graphics g, string title, Item[] items, PickHandler pick, string firstExtra)
        {
            Screen back = screen == Screen.Countries ? Screen.Menu : screen == Screen.Cities ? Screen.Countries : Screen.Cities;
            footBack = delegate { Go(back); };
            if (items == null) { DrawHead(g, title, null); g.DrawString(Lang.T("list.loading"), fMid, bInk, 20, HeadH + 20); return; }

            var all = new List<Item>();
            if (firstExtra != null) { var e = new Item(); e.Token = ""; e.Name = firstExtra; all.Add(e); }
            all.AddRange(items);
            const int rows = 4;
            int gap = 5, rh = (H - HeadH - FootH - gap * (rows + 1)) / rows, lw = W - 70;
            int pages = Math.Max(1, (all.Count + rows - 1) / rows);
            if (listPage >= pages) listPage = pages - 1;
            DrawHead(g, title, (listPage + 1) + "/" + pages);
            for (int i = 0; i < rows; i++)
            {
                int k = listPage * rows + i;
                if (k >= all.Count) break;
                Item it = all[k];
                Btn b = Add(new Rectangle(gap, HeadH + gap + i * (rh + gap), lw, rh), it.Name, null, false, delegate { pick(it); });
                b.Row = true;
            }
            int half = (H - HeadH - FootH - 3 * gap) / 2;
            Add(new Rectangle(W - 58, HeadH + gap, 52, half), "UP", null, false, delegate { if (listPage > 0) listPage--; }).Enabled = listPage > 0;
            Add(new Rectangle(W - 58, HeadH + 2 * gap + half, 52, half), "DN", null, false, delegate { if (listPage < pages - 1) listPage++; }).Enabled = listPage < pages - 1;
            if (manualDest && screen == Screen.Countries)
            {
                footNext = null;
                // anulowanie celu w pasku dolnym (srodek)
                Add(new Rectangle(W / 2 - 70, H - FootH + 3, 140, FootH - 6), Lang.T("dest.cancel"), null, false, delegate
                {
                    net.Send("D||"); manualDest = false; Go(Screen.Map);
                });
            }
        }

        void PickCountry(Item it) { pickedCountry = it.Token; net.Send("Q|cities|" + it.Token); Go(Screen.Cities); }

        void PickCity(Item it)
        {
            pickedCity = it.Token; pickedCityName = it.Name;
            net.Send("Q|companies|" + it.Token);
            Go(Screen.Companies);
        }

        void PickCompany(Item it)
        {
            net.Send("D|" + it.Token + "|" + pickedCity);
            manualDest = true;
            Go(Screen.Map);
        }

        // ---------------- ustawienia ----------------

        void DrawSettings(Graphics g)
        {
            DrawHead(g, Lang.T("set.title"), null);
            footBack = delegate { Go(Screen.Menu); };
            int gap = 6, bw = (W - 4 * gap) / 3, bh = (H - HeadH - FootH - 3 * gap) / 2, y1 = HeadH + gap, y2 = HeadH + 2 * gap + bh;
            Btn b = Add(new Rectangle(gap, y1, bw, bh), Lang.T("menu.voice"), Speaker.Muted ? Lang.T("voice.off") : Lang.T("voice.on"), !Speaker.Muted, delegate { Speaker.Muted = !Speaker.Muted; });
            b.Icon = delegate(Graphics gg, Rectangle rr) { if (!Gfx.Draw(gg, Speaker.Muted ? "menu_speaker_off" : "menu_speaker", rr.X - 2, rr.Y - 2)) IconSpeaker(gg, rr); };
            int vol = Speaker.Volume;
            Add(new Rectangle(2 * gap + bw, y1, bw, bh), Lang.T("set.vol.down"), vol + "/10", false, delegate { Speaker.Volume = Speaker.Volume - 1; Speaker.Say("za"); });
            Add(new Rectangle(3 * gap + 2 * bw, y1, bw, bh), Lang.T("set.vol.up"), vol + "/10", false, delegate { Speaker.Volume = Speaker.Volume + 1; Speaker.Say("za"); });
            Add(new Rectangle(gap, y2, bw, bh), Lang.T("set.view"), Show3D ? Lang.T("set.view.tilt") : Lang.T("set.view.top"), Show3D, delegate { Show3D = !Show3D; });
            Add(new Rectangle(2 * gap + bw, y2, bw, bh), Lang.T("set.fps"), ShowFps ? Lang.T("set.fps.on") : Lang.T("set.fps.off"), ShowFps, delegate { ShowFps = !ShowFps; });
        }
    }
}

