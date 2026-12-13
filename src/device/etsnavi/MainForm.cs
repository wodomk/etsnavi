using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EtsNavi
{
    public partial class MainForm : Form
    {
        const int W = 480, H = 272;
        const int TopH = 52, BottomH = 30;

        readonly NetClient net;
        readonly Timer timer;
        Bitmap back;
        Graphics bg;

        // kolory i narzedzia (tworzone raz: na WinCE alokacje sa drogie)
        readonly Color cMap = Color.FromArgb(22, 36, 74);
        readonly Pen pRoad = new Pen(Color.FromArgb(78, 84, 96), 5);
        readonly Pen pRouteCase = new Pen(Color.FromArgb(240, 246, 255), 11);
        readonly Pen pRoute = new Pen(Color.FromArgb(22, 62, 190), 7);
        readonly Pen pWhite2 = new Pen(Color.White, 2);
        readonly Pen pArrow = new Pen(Color.White, 7);
        readonly Pen pLimit = new Pen(Color.FromArgb(220, 30, 30), 5);
        readonly Pen pBox = new Pen(Color.FromArgb(95, 125, 175), 1);
        readonly SolidBrush bTop = new SolidBrush(Color.FromArgb(52, 96, 160));
        readonly SolidBrush bIcon = new SolidBrush(Color.FromArgb(24, 58, 118));
        readonly SolidBrush bBottom = new SolidBrush(Color.FromArgb(16, 30, 64));
        readonly SolidBrush bPanel = new SolidBrush(Color.FromArgb(18, 36, 76));
        readonly SolidBrush bWhite = new SolidBrush(Color.White);
        readonly SolidBrush bBlack = new SolidBrush(Color.Black);
        readonly SolidBrush bGray = new SolidBrush(Color.FromArgb(170, 188, 215));
        readonly SolidBrush bLabel = new SolidBrush(Color.FromArgb(195, 210, 235));
        readonly SolidBrush bRed = new SolidBrush(Color.FromArgb(255, 70, 60));
        readonly SolidBrush bTruck = new SolidBrush(Color.FromArgb(255, 150, 20));
        readonly SolidBrush bFuel = new SolidBrush(Color.FromArgb(60, 200, 90));
        readonly SolidBrush bFuelLow = new SolidBrush(Color.FromArgb(230, 60, 40));
        readonly Font fBig = new Font("Tahoma", 20, FontStyle.Bold);
        readonly Font fSpeed = new Font("Tahoma", 22, FontStyle.Bold);
        readonly Font fMid = new Font("Tahoma", 11, FontStyle.Bold);
        readonly Font fSmall = new Font("Tahoma", 8, FontStyle.Regular);
        readonly Font fLimit = new Font("Tahoma", 12, FontStyle.Bold);
        readonly Font fLabel = new Font("Tahoma", 9, FontStyle.Bold);

        // mapa ETS2 z karty SD
        readonly MapStore map;
        readonly Pen[] pCls = new Pen[] {
            null,
            new Pen(Color.FromArgb(245, 170, 70), 6),    // 1 autostrada
            new Pen(Color.FromArgb(240, 222, 135), 5),   // 2 dwujezdniowa
            new Pen(Color.FromArgb(178, 194, 220), 4),   // 3 lokalna
            new Pen(Color.FromArgb(178, 194, 220), 4),   // 4 skrzyzowanie
            new Pen(Color.FromArgb(90, 150, 230), 2),    // 5 prom
            new Pen(Color.FromArgb(70, 92, 135), 1),     // 6 kolej
            new Pen(Color.FromArgb(34, 54, 100), 1) };   // 7 obszar (plac, parking)
        readonly SolidBrush[] bCls = new SolidBrush[] {
            null, new SolidBrush(Color.FromArgb(245, 170, 70)), new SolidBrush(Color.FromArgb(240, 222, 135)),
            new SolidBrush(Color.FromArgb(178, 194, 220)), new SolidBrush(Color.FromArgb(178, 194, 220)),
            null, null, new SolidBrush(Color.FromArgb(34, 54, 100)) };
        SolidBrush bMap;
        static readonly byte[] DrawOrder = { 7, 6, 5, 3, 4, 2, 1 };
        readonly Dictionary<int, Point[]> ptPool = new Dictionary<int, Point[]>();
        readonly SolidBrush bCity = new SolidBrush(Color.FromArgb(235, 235, 240));
        readonly Font fCity = new Font("Tahoma", 10, FontStyle.Bold);
        readonly Font fPoi = new Font("Tahoma", 7, FontStyle.Bold);
        readonly SolidBrush[] bPoi = new SolidBrush[] {
            null,
            new SolidBrush(Color.FromArgb(150, 80, 190)),   // 1 firma
            new SolidBrush(Color.FromArgb(40, 160, 70)),    // 2 paliwo
            new SolidBrush(Color.FromArgb(40, 100, 200)),   // 3 parking
            new SolidBrush(Color.FromArgb(120, 120, 130)),  // 4 serwis
            new SolidBrush(Color.FromArgb(200, 120, 30)),   // 5 salon
            new SolidBrush(Color.FromArgb(160, 110, 60)),   // 6 garaz
            new SolidBrush(Color.FromArgb(180, 60, 60)),    // 7 waga
            new SolidBrush(Color.FromArgb(60, 150, 150)),   // 8 agencja
            new SolidBrush(Color.FromArgb(200, 170, 30)),   // 9 widok
            new SolidBrush(Color.FromArgb(40, 120, 200)),   // 10 prom
            new SolidBrush(Color.FromArgb(110, 110, 110)) };// 11 inne
        static readonly string[] PoiLetter = { "", "", "F", "P", "S", "D", "G", "W", "R", "V", "~", "•" };

        float scale = 0.8f;         // piksele na metr (plynny zoom)
        int frames, lastFpsTick = Environment.TickCount, fps, drawMs;
        // automatyczna jakosc rysowania (slabsze nawigacje, np. Lark): 3 pelna, 2 bez obwodek, 1 bez wypelnien, 0 bez drobnych drog przy oddaleniu
        int tilesSum, routeSum, labelSum;
        int quality = 3, goodBlocks, msSum, msCnt, mapMs, blitMs, mapSum, blitSum;
        readonly Rectangle closeRect = new Rectangle(W - 44, 4, 40, 40);

        public MainForm(string host, int port)
        {
            Text = "ETSNavi";
            FormBorderStyle = FormBorderStyle.None;
            ControlBox = false;
            WindowState = FormWindowState.Maximized;
            Bounds = new Rectangle(0, 0, W, H);
            BackColor = Color.Black;

            back = new Bitmap(W, H);
            bg = Graphics.FromImage(back);

            string dir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().GetName().CodeBase);
            State.InitLang(dir);
            map = MapStore.TryOpen(System.IO.Path.Combine(dir, "map\\europe.bin"));
            Speaker.Init(System.IO.Path.Combine(dir, "voice"));
            Gfx.Init(System.IO.Path.Combine(dir, "gfx"));

            net = new NetClient(host, port);
            timer = new Timer();
            timer.Interval = 30;   // ile sie da: wygladzanie ruchu korzysta z kazdej klatki
            timer.Tick += new EventHandler(OnTick);
            timer.Enabled = true;
        }

        void OnTick(object sender, EventArgs e)
        {
            if (State.QuitRequested) { Close(); return; }
            net.Watchdog();
            CheckShotRequest();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // stary panel dotykowy potrafi zglosic jedno dotkniecie dwa razy: ignoruj powtorke w 400 ms
            int now = Environment.TickCount;
            if (now - lastTap < 400) { base.OnMouseDown(e); return; }
            lastTap = now;
            if (screen != Screen.Map) { UiTap(e.X, e.Y); base.OnMouseDown(e); return; }
            if (closeRect.Contains(e.X, e.Y)) Close();
            else if (menuRect.Contains(e.X, e.Y)) Go(Screen.Menu);
            else TapEnter(e.X, e.Y);
            base.OnMouseDown(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            timer.Enabled = false;
            net.Stop();
            base.OnClosed(e);
            Application.Exit();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        int lastErrTick = -10000;

        static string FirstFrame(Exception ex)
        {
            string st = ex.StackTrace ?? "";
            int i = st.IndexOf('\n');
            return (i > 0 ? st.Substring(0, i) : st).Trim();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int t0 = Environment.TickCount;
            Telemetry t; List<Road> roads; List<MapLabel> labels; P2[] route; bool conn;
            lock (State.Sync)
            {
                t = State.Tele == null ? null : State.Tele.Clone();
                roads = State.Roads; labels = State.Labels; route = State.Route; conn = State.Connected;
            }

            Graphics g = bg;
            try
            {
            if (screen != Screen.Map) DrawUi(g, t);
            else
            {
                if (t == null) DrawWaiting(g, conn);
                else
                {
                    Smooth(t);
                    int tm = Environment.TickCount;
                    DrawMap(g, t, roads, labels, route);
                    mapMs = Environment.TickCount - tm;
                    DrawTop(g, t);
                    DrawWidgets(g, t);
                    DrawBottom(g, t);
                    DrawGameClock(g, t);
                    DrawLanes(g, t);
                    DrawAlerts(g);
                    DrawEnterButton(g, t);
                    // mapa zostaje (ostatnia pozycja), ale wyraznie widac, ze nie jest aktualna
                    if (!conn || Environment.TickCount - t.Stamp > 3000) DrawLost(g, conn);
                }
                DrawClose(g);
                DrawMenuButton(g);
                if (ShowFps) g.DrawString(fps + " fps " + drawMs + " ms q" + quality, fSmall, bGray, 4, TopH + 2);
            }
            }
            catch (Exception ex)
            {
                // blad jednej klatki nie moze wywalic okna bledu na ekran nawigacji: zglaszamy go do logu na PC
                int nowErr = Environment.TickCount;
                if (nowErr - lastErrTick > 5000)
                {
                    lastErrTick = nowErr;
                    net.Send("E|" + ex.GetType().Name + ": " + ex.Message + " | " + FirstFrame(ex));
                }
            }
            int tb = Environment.TickCount;
            e.Graphics.DrawImage(back, 0, 0);
            blitMs = Environment.TickCount - tb;

            drawMs = Environment.TickCount - t0;
            msSum += drawMs; mapSum += mapMs; blitSum += blitMs; msCnt++;
            frames++;
            int now = Environment.TickCount;
            if (now - lastFpsTick >= 2000)
            {
                fps = frames * 1000 / (now - lastFpsTick);
                frames = 0; lastFpsTick = now;
                int avg = msSum / Math.Max(1, msCnt);
                if (t != null && screen == Screen.Map)
                {
                    if (avg > 70 && quality > 0) { quality--; goodBlocks = 0; }
                    else if (avg < 30 && quality < 3) { if (++goodBlocks >= 3) { quality++; goodBlocks = 0; } }
                    else goodBlocks = 0;
                }
                net.Send("S|" + fps + "|" + avg + "|" + (t == null ? "brak danych" : "ok") + "|q" + quality +
                         " mapa " + mapSum / Math.Max(1, msCnt) + " ms (kafle " + tilesSum / Math.Max(1, msCnt) + ", trasa " + routeSum / Math.Max(1, msCnt) +
                         ", napisy " + labelSum / Math.Max(1, msCnt) + "), ekran " + blitSum / Math.Max(1, msCnt) + " ms, skala " + scale.ToString("0.00"));
                tilesSum = routeSum = labelSum = 0;
                msSum = mapSum = blitSum = msCnt = 0;
            }
        }

        // tekst dluzszy niz miejsce przewija sie w bok jak w radiu: pauza na poczatku, powolny przesuw, pauza na koncu
        void DrawMarquee(Graphics g, string s, Font f, int x, int y, int w, int h)
        {
            if (string.IsNullOrEmpty(s)) return;
            float tw = g.MeasureString(s, f).Width;
            if (tw <= w) { g.DrawString(s, f, bWhite, x, y); return; }
            float travel = tw - w + 8;
            const float Speed = 30f;                      // px/s
            int scrollMs = (int)(travel / Speed * 1000), cycle = 2000 + scrollMs + 1500;
            int ph = (Environment.TickCount & int.MaxValue) % cycle;
            float off = ph < 2000 ? 0 : ph < 2000 + scrollMs ? (ph - 2000) * Speed / 1000f : travel;
            g.Clip = new Region(new Rectangle(x, y - 2, w, h));
            g.DrawString(s, f, bWhite, x - off, y);
            g.Clip = new Region(new Rectangle(0, 0, W, H));
        }

        // tekst przyciety do szerokosci z wielokropkiem (bez wiszacego przecinka)
        static string FitText(Graphics g, string s, Font f, float maxW)
        {
            if (string.IsNullOrEmpty(s) || g.MeasureString(s, f).Width <= maxW) return s ?? "";
            for (int n = s.Length - 1; n > 0; n--)
            {
                string c = s.Substring(0, n).TrimEnd(',', ' ', '-') + "...";
                if (g.MeasureString(c, f).Width <= maxW) return c;
            }
            return "";
        }

        // zrzut ekranu na zadanie z PC: agent wgrywa plik shot.req, aplikacja zapisuje biezaca klatke do shot.bmp
        int lastShotCheck;
        void CheckShotRequest()
        {
            int now = Environment.TickCount;
            if (now - lastShotCheck < 700) return;
            lastShotCheck = now;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().GetName().CodeBase);
                string req = System.IO.Path.Combine(dir, "shot.req");
                if (!System.IO.File.Exists(req)) return;
                System.IO.File.Delete(req);
                string tmp = System.IO.Path.Combine(dir, "shot.tmp"), bmp = System.IO.Path.Combine(dir, "shot.bmp");
                back.Save(tmp, System.Drawing.Imaging.ImageFormat.Bmp);
                if (System.IO.File.Exists(bmp)) System.IO.File.Delete(bmp);
                System.IO.File.Move(tmp, bmp);
            }
            catch (Exception) { }
        }

        void DrawWaiting(Graphics g, bool conn)
        {
            g.Clear(cMap);
            bool logo = Gfx.Draw(g, "logo", 24, 34);
            g.DrawString("ETSNavi", fBig, bWhite, logo ? 132 : 24, 62);
            g.DrawString(conn ? Lang.T("wait.connected") : State.Status, fMid, bGray, new RectangleF(24, 144, 432, 76));
            g.DrawString(Lang.T(conn ? "wait.hint_game" : "wait.hint_pc"), fSmall, bGray, 24, 226);
        }

        readonly SolidBrush bLost = new SolidBrush(Color.FromArgb(170, 30, 30));
        readonly Pen pLost = new Pen(Color.White, 2);

        // pasek "brak polaczenia" na srodku mapy (CF nie ma przezroczystosci: pelny prostokat)
        void DrawLost(Graphics g, bool conn)
        {
            string title = conn ? Lang.T("lost.nodata") : Lang.T("lost.title");
            string sub;
            if (conn) sub = Lang.T("lost.nodata.sub");
            else
            {
                string st = State.Status ?? "";
                int nl = st.IndexOf('\n');
                sub = nl >= 0 ? st.Substring(nl + 1).Trim('(', ')', ' ') : Lang.T("lost.sub");
            }
            var r = new Rectangle(30, TopH + 34, W - 60, 64);
            g.FillRectangle(bLost, r);
            g.DrawRectangle(pLost, r);
            // miganie ikony co pol sekundy: widac, ze program dziala, tylko nie ma danych
            if ((Environment.TickCount / 500) % 2 == 0) g.FillEllipse(bWhite, r.X + 12, r.Y + 24, 14, 14);
            g.DrawString(title, fMid, bWhite, r.X + 36, r.Y + 8);
            g.DrawString(sub, fSmall, bWhite, new RectangleF(r.X + 36, r.Y + 36, r.Width - 44, 26));
        }

        // ---------------- wygladzanie ruchu ----------------
        // Telemetria przychodzi ~20 razy na s i z drganiami sieci. Pozycje przewidujemy z predkosci i kursu
        // od chwili odbioru pakietu, a wyswietlana pozycja doplywa do przewidywanej (bez skokow).
        float dispX, dispY, dispH;
        bool haveDisp;
        int lastSmoothTick;

        void Smooth(Telemetry t)
        {
            int now = Environment.TickCount;
            float age = Math.Min(now - t.Stamp, 300) / 1000f;
            float v = t.Speed / 3.6f * (t.Gear < 0 ? -1 : 1);
            double hr = t.Heading * Math.PI / 180;
            float px = t.X + (float)Math.Sin(hr) * v * age, py = t.Y + (float)Math.Cos(hr) * v * age;

            float dt = Math.Min(now - lastSmoothTick, 200) / 1000f;
            lastSmoothTick = now;
            float dx = px - dispX, dy = py - dispY;
            if (!haveDisp || dx * dx + dy * dy > 60 * 60)      // start albo teleport: bez wygladzania
            {
                dispX = px; dispY = py; dispH = t.Heading; haveDisp = true;
            }
            else
            {
                // stala czasowa ~80 ms niezaleznie od liczby klatek
                float k = 1f - (float)Math.Exp(-dt / 0.08f);
                dispX += dx * k; dispY += dy * k;
                float dh = t.Heading - dispH;
                while (dh > 180) dh -= 360;
                while (dh < -180) dh += 360;
                dispH += dh * (1f - (float)Math.Exp(-dt / 0.12f));
                if (dispH < 0) dispH += 360; else if (dispH >= 360) dispH -= 360;
            }
            t.X = dispX; t.Y = dispY; t.Heading = dispH;
        }

        readonly Rectangle menuRect = new Rectangle(2, H - BottomH + 2, MenuBtnW, BottomH - 4);
        int lastTap;

        // przycisk "Menu" w lewym dolnym rogu (jak w AutoMapie)
        void DrawMenuButton(Graphics g)
        {
            Grad(g, menuRect, Color.FromArgb(80, 124, 196), Color.FromArgb(30, 64, 132));
            g.DrawRectangle(pBox, menuRect);
            string mt = Lang.T("menu.button");
            SizeF s = g.MeasureString(mt, fMid);
            g.DrawString(mt, fMid, bWhite, menuRect.X + (menuRect.Width - s.Width) / 2, menuRect.Y + (menuRect.Height - s.Height) / 2);
        }

        void DrawClose(Graphics g)
        {
            g.FillRectangle(bPanel, closeRect);
            g.DrawRectangle(pBox, closeRect);
            int cx = closeRect.X + 20, cy = closeRect.Y + 20;
            g.DrawLine(pWhite2, cx - 8, cy - 8, cx + 8, cy + 8);
            g.DrawLine(pWhite2, cx - 8, cy + 8, cx + 8, cy - 8);
        }

        // ---------------- mapa ----------------

        void DrawMap(Graphics g, Telemetry t, List<Road> roads, List<MapLabel> labels, P2[] route)
        {
            g.Clear(cMap);
            float target = ZoomTarget(t);
            // slabsza nawigacja: nie oddalaj tak bardzo (przy skali 0.22 w polu widzenia jest 2x wiecej drog niz przy 0.35)
            if (quality <= 1 && target < 0.35f) target = 0.35f;
            // przyblizanie szybciej niz oddalanie (manewr ma byc widoczny od razu), oddalanie powoli
            scale += (target - scale) * (target > scale ? 0.10f : 0.025f);
            float tt = Show3D ? TiltTarget(t) : 0f;
            tilt += (tt - tilt) * 0.05f;

            float cx = W / 2, cy = H - BottomH - 44;
            double h = t.Heading * Math.PI / 180;
            float fx = (float)Math.Sin(h), fy = (float)Math.Cos(h);   // przod
            float rx = fy, ry = -fx;                                   // prawo
            pcx = cx; pcy = cy; pfx = fx; pfy = fy; prx = rx; pry = ry;
            // promien widocznosci w metrach: najdalszy rog ekranu + wiecej do przodu w widoku pochylonym
            float view = (340 + 260 * tilt) / scale;

            int k0 = Environment.TickCount;
            if (map != null && State.World == "ets2")
                DrawTiles(g, t, cx, cy, fx, fy, rx, ry, view);
            int k1 = Environment.TickCount; tilesSum += k1 - k0;

            foreach (Road r in roads)
            {
                if (r.MaxX < t.X - view || r.MinX > t.X + view || r.MaxY < t.Y - view || r.MinY > t.Y + view) continue;
                g.DrawLines(pRoad, Project(r.Pts, 0, r.Pts.Length, t, cx, cy, fx, fy, rx, ry));
            }

            if (route.Length > 1)
            {
                int start = Math.Max(0, Math.Min(t.RouteIdx + 1, route.Length - 1));
                // tylko najblizszy kawalek trasy (dluga trasa moze miec dziesiatki tysiecy punktow)
                int count = 1;
                float acc = 0, limit = 4 * view;
                while (start + count < route.Length && acc < limit)
                {
                    P2 a = route[start + count - 1], b = route[start + count];
                    acc += Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y);
                    count++;
                }
                // lacznik od ciezarowki do trasy tylko, gdy ciezarowka jest na trasie
                // (na placu firmy trasa zaczyna sie na drodze: linia w poprzek placu wygladala bez sensu)
                P2 s0 = route[start];
                float gap = Math.Abs(s0.X - t.X) + Math.Abs(s0.Y - t.Y);
                int lead = gap < 35 ? 1 : 0;
                var pts = new Point[count + lead];
                if (lead == 1) pts[0] = new Point((int)cx, (int)cy);
                Point[] rest = Project(route, start, count, t, cx, cy, fx, fy, rx, ry);
                Array.Copy(rest, 0, pts, lead, rest.Length);
                int n = CullTail(pts);
                // gruba linia z gestych punktow jest na slabszych nawigacjach bardzo wolna (kazdy odcinek to osobny wielokat),
                // wiec punkty blizej niz 6 px od poprzedniego pomijamy: na ekranie roznicy nie widac
                n = Thin(pts, n, 6);
                if (n > 1)
                {
                    if (n < pts.Length) { var c = new Point[n]; Array.Copy(pts, c, n); pts = c; }
                    int rw = Math.Max(7, Math.Min(quality >= 2 ? 22 : 12, (int)Math.Round(8 * scale)));
                    pRoute.Width = rw; pRouteCase.Width = rw + 4;
                    if (quality >= 1) g.DrawLines(pRouteCase, pts);
                    g.DrawLines(pRoute, pts);
                }
                Point end = ToScreen(route[route.Length - 1], t, cx, cy, fx, fy, rx, ry);
                DrawFlag(g, end.X, end.Y - 18, 3);
            }

            int k2 = Environment.TickCount; routeSum += k2 - k1;
            if (map != null && State.World == "ets2") DrawTileLabels(g, t);
            else lastTiles = null;

            foreach (MapLabel l in labels)
            {
                Point p = ToScreen(l.Pos, t, cx, cy, fx, fy, rx, ry);
                if (p.X < -100 || p.X > W + 100 || p.Y < 0 || p.Y > H) continue;
                SizeF sz = g.MeasureString(l.Text, fLabel);
                g.DrawString(l.Text, fLabel, bLabel, p.X - sz.Width / 2, p.Y - sz.Height / 2);
            }

            labelSum += Environment.TickCount - k2;
            // ciezarowka
            if (Gfx.Draw(g, "truck", (int)cx - 17, (int)cy - 16)) return;
            var tri = new Point[] {
                new Point((int)cx, (int)cy - 15), new Point((int)cx + 11, (int)cy + 11),
                new Point((int)cx, (int)cy + 5), new Point((int)cx - 11, (int)cy + 11) };
            g.FillPolygon(bTruck, tri);
            g.DrawPolygon(pWhite2, tri);
        }

        // ---------------- projekcja: widok z gory <-> pochylony (pseudo-3D) ----------------
        // tilt: 0 = z gory, 1 = pochylony. Punkt przed ciezarowka (f px) oddala sie jak w perspektywie,
        // a pas przy ciezarowce jest splaszczony w pionie (kamera patrzy pod katem).
        const float CamD = 420f, TiltSquash = 0.42f;
        float tilt = 1f;
        float pcx, pcy, pfx, pfy, prx, pry;

        void Proj(float dx, float dy, out float sx, out float sy)
        {
            float r = (dx * prx + dy * pry) * scale, f = (dx * pfx + dy * pfy) * scale;
            float z = CamD + f * tilt;
            if (z < 70) z = 70;                                  // punkty daleko za kamera
            float p = CamD / z;
            sx = pcx + r * p;
            sy = pcy - f * p * (1 - TiltSquash * tilt);
            if (sx < -20000) sx = -20000; else if (sx > 20000) sx = 20000;
            if (sy < -20000) sy = -20000; else if (sy > 20000) sy = 20000;
        }

        // Pochylenie: normalnie widok 3D, przed manewrem (do 220 m) widok z gory, po manewrze powrot.
        static float TiltTarget(Telemetry t)
        {
            bool turn = t.NextType == "L" || t.NextType == "R" || t.NextType == "SL" || t.NextType == "SR" || t.NextType == "KL" || t.NextType == "KR" ||
                        t.NextType == "U" || t.NextType.StartsWith("O");
            if (turn && t.NextDist > 0 && t.NextDist < 300) return 0f;
            return 1f;
        }

        // Zoom [px/m]: postoj = mocne przyblizenie, im szybciej tym dalej; przed manewrem przyblizenie.
        const float ZoomStop = 2.6f, ZoomFast = 0.22f, ZoomFastKmh = 100f;
        const float ZoomManeuver = 1.6f, ManeuverZoomDist = 450f;
        // pikseli od ciezarowki do gornego paska (mapa nad ciezarowka) minus margines
        const float ManeuverAvailPx = (H - BottomH - 44) - TopH - 24;

        // grubosc drogi rosnie z zoomem (mniej wiecej szerokosc jezdni), z minimum dla czytelnosci
        static readonly float[] RoadMeters = { 0, 9, 8, 7, 7, 0, 0, 0 };
        static readonly int[] RoadMinPx = { 1, 4, 4, 3, 3, 2, 1, 1 };
        readonly Pen[][] penCache = new Pen[8][];

        // ciemna obwodka o 2 px szersza od drogi
        readonly Dictionary<int, Pen> casePens = new Dictionary<int, Pen>();
        Pen CasePen(Pen road)
        {
            int w = (int)road.Width + 3;
            Pen p;
            if (!casePens.TryGetValue(w, out p)) { p = new Pen(Color.FromArgb(10, 20, 46), w); casePens[w] = p; }
            return p;
        }

        Pen RoadPen(int cls)
        {
            if (RoadMeters[cls] == 0) return pCls[cls];
            int w = (int)Math.Round(RoadMeters[cls] * scale);
            if (w < RoadMinPx[cls]) w = RoadMinPx[cls];
            if (w > 24) w = 24;
            if (penCache[cls] == null) penCache[cls] = new Pen[25];
            Pen p = penCache[cls][w];
            if (p == null) { p = new Pen(pCls[cls].Color, w); penCache[cls][w] = p; }
            return p;
        }

        static float ZoomTarget(Telemetry t)
        {
            float k = Math.Min(1f, Math.Abs(t.Speed) / ZoomFastKmh);
            k = (float)Math.Pow(k, 1.3);                       // przy ruszaniu prawie bez zmian, mocniej przy wiekszej predkosci
            float z = (float)Math.Exp(Math.Log(ZoomStop) + (Math.Log(ZoomFast) - Math.Log(ZoomStop)) * k);

            bool turn = t.NextType == "L" || t.NextType == "R" || t.NextType == "SL" || t.NextType == "SR" || t.NextType == "KL" || t.NextType == "KR" ||
                        t.NextType == "F" || t.NextType == "U" || t.NextType.StartsWith("O");
            if (turn && t.NextDist > 0 && t.NextDist < ManeuverZoomDist)
            {
                // zoom taki, zeby punkt manewru byl w gornej czesci mapy (widok z gory): im blizej, tym blizej
                float avail = ManeuverAvailPx * 0.85f;
                float zm = avail / Math.Max(t.NextDist, 25f);
                if (zm > ZoomManeuver) zm = ZoomManeuver;
                if (zm < ZoomFast) zm = ZoomFast;
                z = zm;
            }
            return z;
        }

        // ---------------- mapa ETS2 z kafelkow ----------------

        void DrawTiles(Graphics g, Telemetry t, float cx, float cy, float fx, float fy, float rx, float ry, float view)
        {
            int T = map.TileSize;
            int tx0 = (int)Math.Floor((t.X - view) / T) - 1, tx1 = (int)Math.Floor((t.X + view) / T) + 1;
            int ty0 = (int)Math.Floor((t.Y - view) / T) - 1, ty1 = (int)Math.Floor((t.Y + view) / T) + 1;
            var tiles = new List<Tile>();
            for (int tx = tx0; tx <= tx1; tx++)
                for (int ty = ty0; ty <= ty1; ty++)
                {
                    Tile tile = map.Get(tx, ty);
                    if (tile != null) tiles.Add(tile);
                }

            foreach (byte cls in DrawOrder)
            {
                if (cls == 7 && (scale < 0.4f || quality < 2)) continue;
                if ((cls == 5 || cls == 6) && quality < 1 && scale < 1.2f) continue;        // place/parkingi tylko przy zblizeniu
                Pen pen = RoadPen(cls);
                // przy zblizeniu drogi maja ciemna obwodke (jak w AutoMapie): najpierw wszystkie obwodki, potem wnetrza
                int passes = cls >= 1 && cls <= 4 && scale > 0.5f && quality >= 3 ? 2 : 1;
                for (int pass = 0; pass < passes; pass++)
                foreach (Tile tile in tiles)
                {
                    float ox = tile.Tx * T, oy = tile.Ty * T;
                    float lx = t.X - ox, ly = t.Y - oy;          // pozycja ciezarowki w ukladzie kafelka
                    foreach (TileLine l in tile.Lines)
                    {
                        if (l.Cls != cls) continue;
                        if (passes == 2 && pass == 0 && l.Flags != 0) continue;   // wielokaty tylko w 2. przejsciu
                        if (l.MaxX < lx - view || l.MinX > lx + view || l.MaxY < ly - view || l.MinY > ly + view) continue;
                        int n = l.Xy.Length / 2;
                        Point[] pts;
                        if (!ptPool.TryGetValue(n, out pts)) { pts = new Point[n]; ptPool[n] = pts; }
                        for (int i = 0; i < n; i++)
                        {
                            float sx, sy;
                            Proj(l.Xy[2 * i] - lx, l.Xy[2 * i + 1] - ly, out sx, out sy);
                            pts[i] = new Point((int)sx, (int)sy);
                        }
                        if (n < 2) continue;
                        if (l.Flags == 0) g.DrawLines(passes == 2 && pass == 0 ? CasePen(pen) : pen, pts);
                        else if (n > 2 && quality >= 2)
                        {
                            if (bMap == null) bMap = new SolidBrush(cMap);
                            SolidBrush fill = l.Flags == 2 ? bMap : bCls[cls];
                            if (fill != null) g.FillPolygon(fill, pts);
                        }
                    }
                }
            }

            lastTiles = tiles;
            if (tiles.Count == 0 && !map.Exists((int)Math.Floor(t.X / T), (int)Math.Floor(t.Y / T)))
                g.DrawString(Lang.T("map.offmap"), fSmall, bGray, W / 2 - 20, TopH + 2);
        }

        List<Tile> lastTiles;

        // etykiety miast i POI: rysowane po trasie, zeby jej nie zaslaniala
        void DrawTileLabels(Graphics g, Telemetry t)
        {
            if (lastTiles == null || map == null) return;
            int T = map.TileSize;
            bool showPoi = scale > 0.45f;
            foreach (Tile tile in lastTiles)
            {
                float ox = tile.Tx * T, oy = tile.Ty * T;
                foreach (TileLabel lb in tile.Labels)
                {
                    if (lb.Kind != 0 && !showPoi) continue;
                    float fsx, fsy;
                    Proj(ox + lb.X - t.X, oy + lb.Y - t.Y, out fsx, out fsy);
                    int sx = (int)fsx, sy = (int)fsy;
                    if (sx < -60 || sx > W + 60 || sy < TopH - 20 || sy > H) continue;
                    if (lb.Kind == 0)
                    {
                        SizeF sz = g.MeasureString(lb.Text, fCity);
                        g.DrawString(lb.Text, fCity, bCity, sx - sz.Width / 2, sy - sz.Height / 2);
                    }
                    else
                    {
                        int k = lb.Kind < bPoi.Length ? lb.Kind : 11;
                        if (Gfx.DrawCentered(g, "poi_" + k, sx, sy))
                        {
                            if (k == 1 && scale > 0.6f) g.DrawString(lb.Text, fSmall, bLabel, sx + 11, sy - 6);
                            continue;
                        }
                        g.FillRectangle(bPoi[k], sx - 7, sy - 7, 14, 14);
                        g.DrawRectangle(pWhite1, sx - 7, sy - 7, 14, 14);
                        string letter = PoiLetter[k];
                        if (letter.Length > 0)
                        {
                            SizeF ls = g.MeasureString(letter, fPoi);
                            g.DrawString(letter, fPoi, bWhite, sx - ls.Width / 2, sy - ls.Height / 2);
                        }
                        if (k == 1 && scale > 0.6f)
                            g.DrawString(lb.Text, fSmall, bLabel, sx + 9, sy - 6);
                    }
                }
            }
        }

        readonly Pen pWhite1 = new Pen(Color.White, 1);

        // Obcina trase, gdy daleko wychodzi poza ekran (oszczednosc rysowania dlugich odcinkow).
        // usuwa punkty lezace blizej niz minPx od ostatniego zachowanego (pierwszy i ostatni zostaja)
        static int Thin(Point[] pts, int n, int minPx)
        {
            if (n < 3) return n;
            int k = 1;
            for (int i = 1; i < n - 1; i++)
            {
                Point a = pts[k - 1], b = pts[i];
                if (Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y) >= minPx) pts[k++] = b;
            }
            pts[k++] = pts[n - 1];
            return k;
        }

        static int CullTail(Point[] pts)
        {
            for (int i = 1; i < pts.Length; i++)
            {
                Point p = pts[i];
                if (p.X < -1500 || p.X > W + 1500 || p.Y < -1500 || p.Y > H + 1500) return Math.Min(pts.Length, i + 1);
            }
            return pts.Length;
        }

        Point ToScreen(P2 p, Telemetry t, float cx, float cy, float fx, float fy, float rx, float ry)
        {
            float sx, sy;
            Proj(p.X - t.X, p.Y - t.Y, out sx, out sy);
            return new Point((int)sx, (int)sy);
        }

        Point[] Project(P2[] src, int start, int count, Telemetry t, float cx, float cy, float fx, float fy, float rx, float ry)
        {
            var r = new Point[count];
            for (int i = 0; i < count; i++)
            {
                float sx, sy;
                Proj(src[start + i].X - t.X, src[start + i].Y - t.Y, out sx, out sy);
                r[i] = new Point((int)sx, (int)sy);
            }
            return r;
        }

        // ---------------- pasek manewru ----------------

        void DrawTop(Graphics g, Telemetry t)
        {
            Grad(g, new Rectangle(0, 0, W, TopH), Color.FromArgb(78, 128, 192), Color.FromArgb(34, 74, 140));
            g.FillRectangle(bIcon, 0, 0, TopH + 8, TopH);   // jednolite tlo: grafiki manewrow sa na nie wygladzone
            if (t.NextType.Length == 0)
            {
                if (DrawTopInfo(g, t)) return;      // swobodna jazda: termin, odpoczynek, ladunek, zasieg na zmiane
                DrawManeuver(g, "S", 4, 0);
                g.DrawString(Lang.T("top.free"), fBig, bWhite, TopH + 16, 10);
                return;
            }
            float d = t.NextType == "F" && t.NextDist <= 0 ? t.DistRemain : t.NextDist * t.Scale;     // jak w GPS-ie gry
            // jak w zwyklej nawigacji: do 10 km przed manewrem "Prosto", dopiero potem sam manewr
            if (t.NextType != "F" && d > 10000) { t.NextType = "S"; t.NextText = Lang.T("top.straight"); }
            DrawManeuver(g, t.NextType, 4, 0);
            g.DrawString(FormatDist(d), fBig, bWhite, TopH + 16, 2);
            SolidBrush lb;
            string second = TopSecondLine(t, out lb);
            g.DrawString(FitText(g, second, fMid, W - TopH - 70), fMid, lb, TopH + 16, 31);
        }

        void DrawManeuver(Graphics g, string type, int ox, int oy)
        {
            if (Gfx.Draw(g, "man_" + type, ox, oy)) return;           // grafika z folderu gfx
            if (type == "KL") type = "SL"; else if (type == "KR") type = "SR";
            switch (type)
            {
                case "R": Arrow(g, ox, oy, new int[] { 20, 46, 20, 24, 46, 24 }); break;
                case "L": Arrow(g, ox, oy, new int[] { 32, 46, 32, 24, 6, 24 }); break;
                case "SR": Arrow(g, ox, oy, new int[] { 20, 46, 20, 30, 42, 10 }); break;
                case "SL": Arrow(g, ox, oy, new int[] { 32, 46, 32, 30, 10, 10 }); break;
                case "F": DrawFlag(g, ox + 14, oy + 10, 7); break;
                case "U": Arrow(g, ox, oy, new int[] { 34, 48, 34, 12, 14, 12, 14, 36 }); break;
                default:
                    if (type.StartsWith("O"))
                    {
                        // rondo: okrag, wjazd od dolu, numer zjazdu w srodku
                        g.DrawEllipse(pArrow, ox + 12, oy + 8, 28, 28);
                        g.DrawLine(pArrow, ox + 26, oy + 50, ox + 26, oy + 37);
                        string nr = type.Substring(1);
                        if (nr != "0")
                        {
                            SizeF s = g.MeasureString(nr, fMid);
                            g.DrawString(nr, fMid, bWhite, ox + 26 - s.Width / 2, oy + 22 - s.Height / 2);
                        }
                        break;
                    }
                    Arrow(g, ox, oy, new int[] { 26, 46, 26, 6 });
                    break;
            }
        }

        void Arrow(Graphics g, int ox, int oy, int[] xy)
        {
            int n = xy.Length / 2;
            float ex = xy[xy.Length - 2], ey = xy[xy.Length - 1];
            float px = xy[xy.Length - 4], py = xy[xy.Length - 3];
            float len = (float)Math.Sqrt((ex - px) * (ex - px) + (ey - py) * (ey - py));
            float ux = (ex - px) / len, uy = (ey - py) / len, nx = -uy, ny = ux;
            var pts = new Point[n];
            for (int i = 0; i < n; i++) pts[i] = new Point(ox + xy[2 * i], oy + xy[2 * i + 1]);
            pts[n - 1] = new Point((int)(ox + ex - ux * 10), (int)(oy + ey - uy * 10));
            g.DrawLines(pArrow, pts);
            var head = new Point[] {
                new Point((int)(ox + ex + ux * 2), (int)(oy + ey + uy * 2)),
                new Point((int)(ox + ex - ux * 13 + nx * 11), (int)(oy + ey - uy * 13 + ny * 11)),
                new Point((int)(ox + ex - ux * 13 - nx * 11), (int)(oy + ey - uy * 13 - ny * 11)) };
            g.FillPolygon(bWhite, head);
        }

        void DrawFlag(Graphics g, int x, int y, int cell)
        {
            g.FillRectangle(bWhite, x - 2, y, 2, cell * 5);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                    g.FillRectangle(((r + c) & 1) == 0 ? bBlack : bWhite, x + c * cell, y + r * cell, cell, cell);
        }

        // ---------------- predkosc, limit, bieg ----------------

        void DrawWidgets(Graphics g, Telemetry t)
        {
            int y = H - BottomH - 62;
            // predkosc
            Rectangle sp = new Rectangle(6, y, 96, 58);
            g.FillRectangle(bPanel, sp);
            g.DrawRectangle(pBox, sp);
            int kmh = (int)Math.Round(t.Speed);
            string s = kmh.ToString();
            SizeF sz = g.MeasureString(s, fSpeed);
            bool over = t.Limit > 0 && kmh > t.Limit + 2;
            g.DrawString(s, fSpeed, over ? bRed : bWhite, sp.X + (sp.Width - sz.Width) / 2, sp.Y + 2);
            DrawCruise(g, sp);

            // znak ograniczenia
            int lim5 = (int)Math.Round(t.Limit / 5.0) * 5;
            if (t.Limit > 0 && Gfx.Draw(g, "limit_" + lim5, 108, y + 3)) { }
            else if (t.Limit > 0)
            {
                int d = 48, lx = 110, ly = y + 5;
                g.FillEllipse(bWhite, lx, ly, d, d);
                g.DrawEllipse(pLimit, lx + 2, ly + 2, d - 4, d - 4);
                string ls = t.Limit.ToString();
                SizeF lsz = g.MeasureString(ls, fLimit);
                g.DrawString(ls, fLimit, bBlack, lx + (d - lsz.Width) / 2, ly + (d - lsz.Height) / 2);
            }

            // bieg + obroty + paliwo
            Rectangle gr = new Rectangle(W - 74, y, 68, 58);
            g.FillRectangle(bPanel, gr);
            g.DrawRectangle(pBox, gr);
            string gs = t.Gear == 0 ? "N" : t.Gear < 0 ? "R" : t.Gear.ToString();
            SizeF gsz = g.MeasureString(gs, fBig);
            g.DrawString(gs, fBig, bWhite, gr.X + (gr.Width - gsz.Width) / 2, gr.Y);
            g.DrawString(Lang.F("unit.rpm", t.Rpm), fSmall, bGray, gr.X + 8, gr.Y + 33);
            float frac = t.FuelCap > 0 ? t.Fuel / t.FuelCap : 0;
            g.FillRectangle(bBlack, gr.X + 6, gr.Y + 48, gr.Width - 12, 5);
            g.FillRectangle(frac < 0.15f ? bFuelLow : bFuel, gr.X + 6, gr.Y + 48, (int)((gr.Width - 12) * frac), 5);
        }

        // ---------------- pasek dolny ----------------

        void DrawBottom(Graphics g, Telemetry t)
        {
            int y = H - BottomH;
            Grad(g, new Rectangle(0, y, W, BottomH), Color.FromArgb(36, 66, 124), Color.FromArgb(14, 30, 66));
            DrawMarquee(g, t.Street, fMid, MenuBtnW + 10, y + 6, 190 - MenuBtnW, 24);
            if (t.DistRemain <= 0) return;
            string arriveText;
            if (t.GameMinutes >= 0)
                arriveText = GameClock(t.GameMinutes + (long)Math.Round(t.Eta / 60));   // przyjazd wg zegara gry
            else arriveText = DateTime.Now.AddSeconds(t.Eta).ToString("HH:mm");
            string info = FormatDist(t.DistRemain) + "   " + FormatTime(t.Eta) + "   ";
            SizeF sa = g.MeasureString(arriveText, fMid);
            SizeF sz = g.MeasureString(info, fMid);
            float ax = W - sa.Width - 8;
            g.DrawString(arriveText, fMid, bWhite, ax, y + 6);
            DrawFlag(g, (int)ax - 12, y + 9, 2);                 // flaga = godzina przyjazdu
            g.DrawString(info, fMid, bWhite, ax - 16 - sz.Width, y + 6);
        }

        static string GameClock(long m)
        {
            string[] days = Lang.T("days").Split(new char[] { ',' });
            int d = (int)((m / 1440) % 7);
            return (d < days.Length ? days[d] : "") + " " + ((m / 60) % 24).ToString("00") + ":" + (m % 60).ToString("00");
        }

        // ---------------- asystent pasa ruchu ----------------
        readonly Pen pLaneOn = new Pen(Color.White, 3);
        readonly Pen pLaneOff = new Pen(Color.FromArgb(95, 100, 112), 3);
        readonly SolidBrush bLaneOn = new SolidBrush(Color.White);
        readonly SolidBrush bLaneOff = new SolidBrush(Color.FromArgb(95, 100, 112));
        readonly SolidBrush bLaneActive = new SolidBrush(Color.FromArgb(18, 110, 70));
        const int LaneW = 30, LaneH = 36;

        void DrawLanes(Graphics g, Telemetry t)
        {
            Lane[] lanes = t.Lanes;
            if (lanes == null || lanes.Length < 2 || t.NextDist <= 0 || t.NextDist > 400) return;
            int w = lanes.Length * LaneW;
            int x0 = W / 2 - w / 2, y0 = TopH + 2;
            g.FillRectangle(bPanel, x0 - 2, y0, w + 4, LaneH + 2);
            for (int i = 0; i < lanes.Length; i++)
            {
                Lane l = lanes[i];
                int x = x0 + i * LaneW;
                bool on = l.Active != Lane.None;
                if (on) g.FillRectangle(bLaneActive, x + 1, y0 + 1, LaneW - 2, LaneH);
                if (i > 0) g.DrawLine(pBox, x, y0 + 4, x, y0 + LaneH - 2);
                // najpierw kierunki niewlasciwe (szare), na wierzchu wlasciwy (bialy)
                foreach (int b in l.Branches)
                    if (!on || b != l.Active)
                        if (!Gfx.Draw(g, "lane_" + b + "_off", x + 1, y0 + 2)) LaneArrow(g, pLaneOff, bLaneOff, x + LaneW / 2, y0 + LaneH - 3, b);
                if (on && !Gfx.Draw(g, "lane_" + l.Active + "_on", x + 1, y0 + 2))
                    LaneArrow(g, pLaneOn, bLaneOn, x + LaneW / 2, y0 + LaneH - 3, l.Active);
            }
        }

        // strzalka pasa: trzon od dolu, potem odcinek w kierunku skretu z grotem
        void LaneArrow(Graphics g, Pen pen, SolidBrush brush, int cx, int bottom, int branch)
        {
            if (branch == 4 || branch == 14)
            {
                int s = branch == 4 ? -1 : 1;           // zawracanie w lewo / w prawo
                var p = new Point[] { new Point(cx, bottom), new Point(cx, bottom - 24), new Point(cx + s * 9, bottom - 24), new Point(cx + s * 9, bottom - 14) };
                g.DrawLines(pen, p);
                Head(g, brush, cx + s * 9, bottom - 10, 0, 1);
                return;
            }
            double a;
            switch (branch)
            {
                case 1: a = -40; break;
                case 2: a = -90; break;
                case 3: a = -135; break;
                case 11: a = 40; break;
                case 12: a = 90; break;
                case 13: a = 135; break;
                default: a = 0; break;                  // prosto, wlaczenie
            }
            double r = a * Math.PI / 180;
            int midY = bottom - 14;
            float dx = (float)Math.Sin(r), dy = (float)-Math.Cos(r);
            int ex = (int)(cx + dx * 11), ey = (int)(midY + dy * 11);
            if (a == 0) { g.DrawLine(pen, cx, bottom, cx, bottom - 22); Head(g, brush, cx, bottom - 26, 0, -1); return; }
            g.DrawLine(pen, cx, bottom, cx, midY);
            g.DrawLine(pen, cx, midY, ex, ey);
            Head(g, brush, (int)(ex + dx * 4), (int)(ey + dy * 4), dx, dy);
        }

        static void Head(Graphics g, SolidBrush brush, int x, int y, float dx, float dy)
        {
            float nx = -dy, ny = dx;
            g.FillPolygon(brush, new Point[] {
                new Point((int)(x + dx * 2), (int)(y + dy * 2)),
                new Point((int)(x - dx * 6 + nx * 5), (int)(y - dy * 6 + ny * 5)),
                new Point((int)(x - dx * 6 - nx * 5), (int)(y - dy * 6 - ny * 5)) });
        }

        // biezacy zegar gry w prawym gornym rogu mapy
        void DrawGameClock(Graphics g, Telemetry t)
        {
            if (t.GameMinutes < 0) return;
            string s = GameClock(t.GameMinutes);
            SizeF sz = g.MeasureString(s, fMid);
            var r = new Rectangle(W - (int)sz.Width - 14, TopH + 4, (int)sz.Width + 10, 20);
            g.FillRectangle(bPanel, r);
            g.DrawRectangle(pBox, r);
            g.DrawString(s, fMid, bWhite, r.X + 5, r.Y + 2);
        }


        static string FormatDist(float m)
        {
            if (m < 1000) return Lang.F("unit.m", (int)(Math.Round(m / 10) * 10));
            if (m < 10000) return Lang.F("unit.km", (m / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace(".", Lang.T("num.dec")));
            return Lang.F("unit.km", (int)Math.Round(m / 1000));
        }

        static string FormatTime(float s)
        {
            int min = (int)Math.Ceiling(s / 60);
            if (min < 60) return Lang.F("unit.min", min);
            return Lang.F("unit.hmin", min / 60, (min % 60).ToString("00"));
        }
    }
}




