// Wyglad programu na PC: kolory z nawigacji (granat, niebieska trasa, bursztyn drogi), krój Bahnschrift (DIN z oznakowania drog).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

static class Theme
{
    public static readonly Color Navy = Color.FromArgb(0x16, 0x24, 0x4A);      // panel boczny, ekran trasy
    public static readonly Color NavyLight = Color.FromArgb(0x24, 0x36, 0x66);
    public static readonly Color NavyText = Color.FromArgb(0xB9, 0xC6, 0xE4);
    public static readonly Color Bg = Color.FromArgb(0xEE, 0xF1, 0xF6);        // tlo tresci
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = Color.FromArgb(0x17, 0x20, 0x3A);
    public static readonly Color Muted = Color.FromArgb(0x5E, 0x6A, 0x84);
    public static readonly Color Line = Color.FromArgb(0xD9, 0xDF, 0xEA);
    public static readonly Color Route = Color.FromArgb(0x1E, 0x4F, 0xD0);      // akcja, trasa
    public static readonly Color RouteDark = Color.FromArgb(0x17, 0x3E, 0xA8);
    public static readonly Color Amber = Color.FromArgb(0xE9, 0xA2, 0x3B);      // uwaga
    public static readonly Color Ok = Color.FromArgb(0x2E, 0x9E, 0x5B);
    public static readonly Color Bad = Color.FromArgb(0xC8, 0x41, 0x2F);
    public static readonly Color Idle = Color.FromArgb(0x8A, 0x96, 0xAE);

    public static float S = 1f;   // skala DPI
    public static int P(float px) { return (int)Math.Round(px * S); }

    static string Family(string want, string fallback)
    {
        using (var fc = new InstalledFontCollection())
            foreach (FontFamily f in fc.Families) if (f.Name == want) return want;
        return fallback;
    }

    static string sign, text;
    public static string SignFamily { get { return sign ?? (sign = Family("Bahnschrift", "Segoe UI")); } }
    public static string TextFamily { get { return text ?? (text = Family("Segoe UI", "Tahoma")); } }

    // rozmiary w punktach: skaluje je juz Windows
    public static Font Sign(float pt, bool bold = true) { return new Font(SignFamily + (bold && SignFamily == "Bahnschrift" ? " SemiBold" : ""), pt, bold && SignFamily != "Bahnschrift" ? FontStyle.Bold : FontStyle.Regular); }
    public static Font Text(float pt, FontStyle st = FontStyle.Regular) { return new Font(TextFamily, pt, st); }

    public static readonly Font H1 = Sign(20f), H2 = Sign(13f), H3 = Sign(11f);
    public static readonly Font Body = Text(9.5f), BodyBold = Text(9.5f, FontStyle.Bold), Small = Text(8.5f), Mono = new Font("Consolas", 9f);

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    public static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
}
