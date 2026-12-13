// Generator grafik dla nawigacji ETSNavi (folder gfx na karcie). Rysuje z wygladzaniem na PC.
// WinCE nie ma kanalu alfa przy rysowaniu: tylko jeden kolor przezroczysty (magenta 255,0,255).
// Dlatego kazdy obrazek jest rysowany na przezroczystym tle, a potem:
//   - piksele w pelni przezroczyste -> magenta (kolor-klucz),
//   - polprzezroczyste (wygladzone krawedzie) -> zmieszane z kolorem tla, na ktorym beda lezec.
// Mozna podmienic dowolny plik na wlasny (ta sama nazwa i rozmiar, BMP 24-bit, tlo magenta).
//
// MakeGfx.exe <katalog wyjsciowy>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

static class MakeGfx
{
    static readonly Color Key = Color.FromArgb(255, 0, 255);
    static readonly Color MapBg = Color.FromArgb(22, 36, 74);        // tlo mapy
    static readonly Color IconBg = Color.FromArgb(24, 58, 118);      // kwadrat manewru w gornym pasku
    static readonly Color LaneOn = Color.FromArgb(18, 110, 70), LaneOff = Color.FromArgb(18, 36, 76);
    static readonly Color TileBg = Color.FromArgb(178, 205, 232);    // kafelki menu
    static string outDir;

    static int Main(string[] a)
    {
        outDir = a[0];
        Directory.CreateDirectory(outDir);
        int n = 0;
        for (int v = 5; v <= 150; v += 5) { Save("limit_" + v, 52, 52, MapBg, g => Limit(g, 52, v)); n++; }
        foreach (var t in new[] { "S", "L", "R", "SL", "SR", "U", "KL", "KR", "F" }) { Save("man_" + t, 52, 52, IconBg, g => Maneuver(g, t)); n++; }
        for (int e = 0; e <= 9; e++) { int ex = e; Save("man_O" + e, 52, 52, IconBg, g => Roundabout(g, ex)); n++; }
        foreach (int b in new[] { 0, 1, 2, 3, 4, 11, 12, 13, 14 })
        {
            Save("lane_" + b + "_on", 28, 34, LaneOn, g => LaneArrow(g, b, Color.White)); n++;
            Save("lane_" + b + "_off", 28, 34, LaneOff, g => LaneArrow(g, b, Color.FromArgb(110, 128, 160))); n++;
        }
        string[] poi = { "", "company", "fuel", "parking", "service", "dealer", "garage", "weigh", "recruit", "view", "ferry", "other" };
        for (int k = 1; k < poi.Length; k++) { int kk = k; Save("poi_" + kk, 20, 20, MapBg, g => Poi(g, kk)); n++; }
        Save("truck", 34, 34, MapBg, Truck); n++;
        Save("logo", 92, 92, MapBg, g => Logo(g, 92)); n++;                                   // ekran startowy
        Save("logo_s", 24, 24, Color.FromArgb(205, 221, 238), g => Logo(g, 24)); n++;         // naglowek menu
        foreach (var ic in new[] { "truck", "gauge", "flag", "wrench", "speaker", "speaker_off", "map" }) { string i2 = ic; Save("menu_" + i2, 44, 44, TileBg, g => MenuIcon(g, i2)); n++; }
        // sygnal dzwiekowy zdarzen (wlasny, generowany): dwa tony, 16 bit mono 22050 Hz, do folderu voice na nawigacji
        string snd = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outDir)), "sounds");
        Directory.CreateDirectory(snd);
        Chime(Path.Combine(snd, "ding.wav"));
        Console.WriteLine("zapisano " + n + " grafik w " + outDir);
        return 0;
    }

    static void Chime(string file)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var tone in new[] { new[] { 880.0, 0.16 }, new[] { 1318.5, 0.32 } })
        {
            int n = (int)(rate * tone[1]);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate, env = Math.Exp(-t * 9) * Math.Min(1, i / 60.0);
                double v = (Math.Sin(2 * Math.PI * tone[0] * t) + 0.3 * Math.Sin(4 * Math.PI * tone[0] * t)) * env * 0.45;
                samples.Add((short)(v * short.MaxValue));
            }
        }
        using (var w = new BinaryWriter(File.Create(file)))
        {
            int data = samples.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(data);
            foreach (short s in samples) w.Write(s);
        }
    }

    // rysuje na przezroczystym ARGB, potem splaszcza do RGB z kolorem-kluczem
    static void Save(string name, int w, int h, Color bg, Action<Graphics> draw, bool opaque = false)
    {
        using (var src = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(src))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (opaque) g.Clear(bg); else g.Clear(Color.Transparent);
                draw(g);
            }
            using (var dst = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color c = src.GetPixel(x, y);
                        if (c.A < 8) { dst.SetPixel(x, y, Key); continue; }
                        int r = (c.R * c.A + bg.R * (255 - c.A)) / 255, gg = (c.G * c.A + bg.G * (255 - c.A)) / 255, b = (c.B * c.A + bg.B * (255 - c.A)) / 255;
                        if (r == 255 && gg == 0 && b == 255) gg = 1;    // nie trafic przypadkiem w klucz
                        dst.SetPixel(x, y, Color.FromArgb(r, gg, b));
                    }
                dst.Save(Path.Combine(outDir, name + ".bmp"), ImageFormat.Bmp);
            }
        }
    }

    static Font FitFont(Graphics g, string s, float maxW, float maxH, string family = "Arial")
    {
        for (float size = maxH; size > 4; size -= 0.5f)
        {
            var f = new Font(family, size, FontStyle.Bold, GraphicsUnit.Pixel);
            SizeF sz = g.MeasureString(s, f);
            if (sz.Width <= maxW && sz.Height <= maxH * 1.25f) return f;
            f.Dispose();
        }
        return new Font(family, 6, FontStyle.Bold, GraphicsUnit.Pixel);
    }

    static void CenterText(Graphics g, string s, Font f, Brush b, RectangleF r)
    {
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(s, f, b, r, sf);
    }

    // ---- znak ograniczenia predkosci (wzor wiedenski: bialy, czerwona obwodka, czarna liczba) ----
    static void Limit(Graphics g, int d, int v)
    {
        float m = 1.5f;
        g.FillEllipse(Brushes.White, m, m, d - 2 * m, d - 2 * m);
        float ring = d * 0.12f;
        using (var p = new Pen(Color.FromArgb(214, 20, 26), ring)) g.DrawEllipse(p, m + ring / 2, m + ring / 2, d - 2 * m - ring, d - 2 * m - ring);
        using (var p = new Pen(Color.FromArgb(60, 0, 0, 0), 1)) g.DrawEllipse(p, m, m, d - 2 * m, d - 2 * m);
        string s = v.ToString();
        float inner = d - 2 * m - 2 * ring;
        using (var f = FitFont(g, s, inner * (s.Length > 2 ? 0.86f : 0.78f), inner * 0.58f))
            CenterText(g, s, f, Brushes.Black, new RectangleF(0, 1, d, d));
    }

    // ---- strzalki manewrow ----
    static GraphicsPath ArrowPath(PointF[] pts, float width)
    {
        var gp = new GraphicsPath();
        gp.AddLines(pts);
        return gp;
    }

    static void ArrowStroke(Graphics g, PointF[] pts, Color c, float w)
    {
        PointF end = pts[pts.Length - 1], prev = pts[pts.Length - 2];
        float dx = end.X - prev.X, dy = end.Y - prev.Y, l = (float)Math.Sqrt(dx * dx + dy * dy);
        dx /= l; dy /= l;
        float head = w * 1.9f, hw = w * 1.45f;
        var shaft = (PointF[])pts.Clone();
        shaft[shaft.Length - 1] = new PointF(end.X - dx * head * 0.8f, end.Y - dy * head * 0.8f);
        var tri = new[] {
            new PointF(end.X + dx * 2, end.Y + dy * 2),
            new PointF(end.X - dx * head - dy * hw, end.Y - dy * head + dx * hw),
            new PointF(end.X - dx * head + dy * hw, end.Y - dy * head - dx * hw) };
        // cien
        using (var sp = new Pen(Color.FromArgb(90, 0, 0, 0), w + 3) { LineJoin = LineJoin.Round, StartCap = LineCap.Flat })
        {
            var s2 = Shift(shaft, 1.5f); g.DrawLines(sp, s2);
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPolygon(sb, Shift(tri, 1.5f));
        }
        using (var p = new Pen(c, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Flat }) g.DrawLines(p, shaft);
        using (var b = new SolidBrush(c)) g.FillPolygon(b, tri);
    }

    static PointF[] Shift(PointF[] p, float d) { var r = new PointF[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = new PointF(p[i].X + d, p[i].Y + d); return r; }
    static PointF P(float x, float y) { return new PointF(x, y); }

    static void Maneuver(Graphics g, string t)
    {
        Color w = Color.White, dim = Color.FromArgb(120, 150, 200);
        switch (t)
        {
            case "S": ArrowStroke(g, new[] { P(26, 48), P(26, 6) }, w, 8); break;
            case "L": ArrowStroke(g, new[] { P(32, 48), P(32, 26), P(6, 26) }, w, 8); break;
            case "R": ArrowStroke(g, new[] { P(20, 48), P(20, 26), P(46, 26) }, w, 8); break;
            case "SL": ArrowStroke(g, new[] { P(32, 48), P(32, 32), P(12, 10) }, w, 8); break;
            case "SR": ArrowStroke(g, new[] { P(20, 48), P(20, 32), P(40, 10) }, w, 8); break;
            case "U": ArrowStroke(g, new[] { P(36, 48), P(36, 16), P(34, 10), P(26, 7), P(18, 10), P(16, 16), P(16, 34) }, w, 7); break;
            case "KL":   // rozwidlenie: lewa galaz aktywna
                ArrowStroke(g, new[] { P(26, 48), P(26, 32), P(40, 10) }, dim, 6);
                ArrowStroke(g, new[] { P(26, 48), P(26, 32), P(12, 10) }, w, 8); break;
            case "KR":
                ArrowStroke(g, new[] { P(26, 48), P(26, 32), P(12, 10) }, dim, 6);
                ArrowStroke(g, new[] { P(26, 48), P(26, 32), P(40, 10) }, w, 8); break;
            case "F": Flag(g, 12, 6, 30, 22); break;
        }
    }

    static void Flag(Graphics g, float x, float y, float w, float h)
    {
        using (var p = new Pen(Color.White, 3)) g.DrawLine(p, x, y, x, y + h + 18);
        int cols = 5, rows = 4;
        float cw = w / cols, ch = h / rows;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                g.FillRectangle(((r + c) & 1) == 0 ? Brushes.Black : Brushes.White, x + 1.5f + c * cw, y + r * ch, cw, ch);
        using (var p = new Pen(Color.FromArgb(120, 0, 0, 0), 1)) g.DrawRectangle(p, x + 1.5f, y, w, h);
    }

    static void Roundabout(Graphics g, int exit)
    {
        using (var p = new Pen(Color.White, 6)) g.DrawEllipse(p, 12, 8, 28, 28);
        using (var p = new Pen(Color.White, 6) { StartCap = LineCap.Flat }) g.DrawLine(p, 26, 50, 26, 37);
        if (exit > 0)
        {
            using (var f = new Font("Arial", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                CenterText(g, exit.ToString(), f, Brushes.White, new RectangleF(12, 8, 28, 29));
        }
    }

    // ---- strzalki pasow ----
    static void LaneArrow(Graphics g, int b, Color c)
    {
        float cx = 14, bottom = 31;
        double a;
        switch (b) { case 1: a = -40; break; case 2: a = -90; break; case 3: a = -135; break; case 11: a = 40; break; case 12: a = 90; break; case 13: a = 135; break; default: a = 0; break; }
        if (b == 4 || b == 14)
        {
            float s = b == 4 ? -1 : 1;
            ArrowStroke(g, new[] { P(cx - s * 4, bottom), P(cx - s * 4, 10), P(cx + s * 5, 10), P(cx + s * 5, 22) }, c, 3.2f);
            return;
        }
        if (a == 0) { ArrowStroke(g, new[] { P(cx, bottom), P(cx, 4) }, c, 3.5f); return; }
        double r = a * Math.PI / 180;
        float mid = bottom - 13;
        ArrowStroke(g, new[] { P(cx, bottom), P(cx, mid), P(cx + (float)Math.Sin(r) * 11, mid - (float)Math.Cos(r) * 11) }, c, 3.5f);
    }

    // ---- POI ----
    static void Poi(Graphics g, int k)
    {
        Color[] cols = { Color.Gray, Color.FromArgb(150, 80, 190), Color.FromArgb(40, 160, 70), Color.FromArgb(40, 100, 210),
            Color.FromArgb(120, 125, 140), Color.FromArgb(210, 125, 30), Color.FromArgb(165, 110, 60), Color.FromArgb(190, 60, 60),
            Color.FromArgb(60, 150, 150), Color.FromArgb(205, 170, 30), Color.FromArgb(40, 120, 210), Color.FromArgb(110, 110, 110) };
        using (var gp = RoundRect(1, 1, 18, 18, 4))
        {
            using (var b = new SolidBrush(cols[k])) g.FillPath(b, gp);
            using (var p = new Pen(Color.White, 1.5f)) g.DrawPath(p, gp);
        }
        string[] letters = { "", "", "", "P", "", "D", "G", "W", "R", "", "", "?" };
        switch (k)
        {
            case 1:  // firma: budynek
                g.FillRectangle(Brushes.White, 5, 7, 10, 8); g.FillRectangle(new SolidBrush(cols[1]), 8, 10, 4, 5); break;
            case 2:  // dystrybutor
                g.FillRectangle(Brushes.White, 5, 5, 7, 11); g.FillRectangle(new SolidBrush(cols[2]), 6, 6, 5, 3);
                using (var p = new Pen(Color.White, 1.5f)) g.DrawLines(p, new[] { P(12, 8), P(15, 10), P(15, 14) }); break;
            case 4:  // klucz
                using (var p = new Pen(Color.White, 2.5f)) g.DrawLine(p, 6, 14, 13, 7);
                g.FillEllipse(Brushes.White, 11, 4, 6, 6); break;
            case 9:  // punkt widokowy: oko
                g.FillEllipse(Brushes.White, 4, 7, 12, 7); g.FillEllipse(new SolidBrush(cols[9]), 8, 8, 4, 5); break;
            case 10: // prom
                g.FillPolygon(Brushes.White, new[] { P(4, 11), P(16, 11), P(14, 15), P(6, 15) }); g.FillRectangle(Brushes.White, 8, 6, 4, 5); break;
            default:
                using (var f = new Font("Arial", 12, FontStyle.Bold, GraphicsUnit.Pixel)) CenterText(g, letters[k], f, Brushes.White, new RectangleF(0, 1, 20, 19));
                break;
        }
    }

    static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        var gp = new GraphicsPath();
        gp.AddArc(x, y, 2 * r, 2 * r, 180, 90); gp.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        gp.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90); gp.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    // ---- kursor ciezarowki ----
    // logo ETSNavi (jak ikona programu na PC): granatowy kwadrat, droga w perspektywie, niebieska trasa, strzalka
    static void Logo(Graphics g, int n)
    {
        float s = n / 256f;
        int r = (int)(48 * s);
        var p = new GraphicsPath();
        p.AddArc(0, 0, 2 * r, 2 * r, 180, 90); p.AddArc(n - 2 * r - 1, 0, 2 * r, 2 * r, 270, 90);
        p.AddArc(n - 2 * r - 1, n - 2 * r - 1, 2 * r, 2 * r, 0, 90); p.AddArc(0, n - 2 * r - 1, 2 * r, 2 * r, 90, 90); p.CloseFigure();
        using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(0, n), Color.FromArgb(36, 58, 112), Color.FromArgb(16, 26, 56))) g.FillPath(bg, p);
        PointF[] road = { new PointF(100 * s, 40 * s), new PointF(156 * s, 40 * s), new PointF(232 * s, 250 * s), new PointF(24 * s, 250 * s) };
        using (var b = new SolidBrush(Color.FromArgb(245, 170, 70))) g.FillPolygon(b, road);
        PointF[] route = { new PointF(118 * s, 40 * s), new PointF(138 * s, 40 * s), new PointF(170 * s, 250 * s), new PointF(86 * s, 250 * s) };
        using (var b = new SolidBrush(Color.FromArgb(22, 62, 190))) g.FillPolygon(b, route);
        PointF[] arrow = { new PointF(128 * s, 118 * s), new PointF(184 * s, 222 * s), new PointF(128 * s, 196 * s), new PointF(72 * s, 222 * s) };
        g.FillPolygon(Brushes.White, arrow);
        using (var pen = new Pen(Color.FromArgb(16, 26, 56), Math.Max(1f, 6 * s))) g.DrawPolygon(pen, arrow);
    }

    static void Truck(Graphics g)
    {
        var tri = new[] { P(17, 2), P(31, 30), P(17, 23), P(3, 30) };
        using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPolygon(sb, Shift(tri, 1.5f));
        using (var gp = new GraphicsPath()) { gp.AddPolygon(tri); using (var lb = new LinearGradientBrush(new RectangleF(3, 2, 28, 28), Color.FromArgb(255, 200, 60), Color.FromArgb(235, 110, 10), 90f)) g.FillPath(lb, gp); }
        using (var p = new Pen(Color.White, 2) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, tri);
    }

    // ---- ikony menu ----
    static void MenuIcon(Graphics g, string n)
    {
        Color ink = Color.FromArgb(18, 30, 62);
        switch (n)
        {
            case "truck":
                using (var lb = new LinearGradientBrush(new RectangleF(2, 8, 26, 22), Color.White, Color.FromArgb(170, 190, 215), 90f)) g.FillRectangle(lb, 2, 10, 26, 20);
                using (var p = new Pen(ink, 2)) g.DrawRectangle(p, 2, 10, 26, 20);
                using (var lb = new LinearGradientBrush(new RectangleF(29, 14, 13, 16), Color.FromArgb(90, 160, 240), Color.FromArgb(30, 80, 170), 90f)) g.FillRectangle(lb, 29, 15, 13, 15);
                using (var p = new Pen(ink, 2)) g.DrawRectangle(p, 29, 15, 13, 15);
                g.FillRectangle(new SolidBrush(Color.FromArgb(200, 230, 255)), 32, 17, 7, 5);
                g.FillEllipse(new SolidBrush(ink), 6, 27, 10, 10); g.FillEllipse(new SolidBrush(ink), 30, 27, 10, 10);
                g.FillEllipse(Brushes.Silver, 9, 30, 4, 4); g.FillEllipse(Brushes.Silver, 33, 30, 4, 4);
                break;
            case "gauge":
                g.FillEllipse(Brushes.White, 3, 3, 38, 38);
                using (var p = new Pen(ink, 3)) g.DrawEllipse(p, 3, 3, 38, 38);
                using (var p = new Pen(Color.FromArgb(40, 170, 80), 4)) g.DrawArc(p, 9, 9, 26, 26, 150, 120);
                using (var p = new Pen(Color.FromArgb(220, 50, 40), 4)) g.DrawArc(p, 9, 9, 26, 26, 270, 120);
                using (var p = new Pen(ink, 3) { EndCap = LineCap.Round }) g.DrawLine(p, 22, 22, 31, 12);
                g.FillEllipse(new SolidBrush(ink), 18, 18, 8, 8);
                break;
            case "flag": Flag(g, 10, 4, 28, 22); break;
            case "wrench":
                using (var p = new Pen(Color.FromArgb(120, 130, 150), 7) { StartCap = LineCap.Round }) g.DrawLine(p, 9, 36, 28, 15);
                g.FillEllipse(new SolidBrush(Color.FromArgb(120, 130, 150)), 22, 4, 18, 18);
                g.FillEllipse(new SolidBrush(TileBg), 28, 7, 8, 8);
                using (var p = new Pen(Color.FromArgb(220, 60, 40), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, 8, 10, 22, 28);
                break;
            case "speaker":
            case "speaker_off":
                g.FillRectangle(new SolidBrush(ink), 6, 16, 9, 12);
                g.FillPolygon(new SolidBrush(ink), new[] { P(15, 16), P(26, 6), P(26, 38), P(15, 28) });
                if (n == "speaker_off")
                    using (var p = new Pen(Color.FromArgb(210, 30, 20), 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    { g.DrawLine(p, 30, 15, 40, 29); g.DrawLine(p, 30, 29, 40, 15); }
                else
                    using (var p = new Pen(ink, 2.5f)) { g.DrawArc(p, 22, 13, 12, 18, -60, 120); g.DrawArc(p, 21, 7, 20, 30, -60, 120); }
                break;
            case "map":
                var tri = new[] { P(22, 3), P(38, 39), P(22, 30), P(6, 39) };
                using (var lb = new LinearGradientBrush(new RectangleF(6, 3, 32, 36), Color.FromArgb(255, 200, 60), Color.FromArgb(235, 110, 10), 90f)) g.FillPolygon(lb, tri);
                using (var p = new Pen(ink, 2) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, tri);
                break;
        }
    }
}

