using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace EtsNavi
{
    // Grafiki z folderu gfx obok exe (generowane przez tools/gfx/MakeGfx.cs, mozna podmieniac na wlasne).
    // BMP 24-bit, magenta (255,0,255) = przezroczyste. Brak pliku -> null (rysujemy wektorowo jak dawniej).
    public static class Gfx
    {
        static string dir;
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly ImageAttributes key = new ImageAttributes();

        public static void Init(string folder)
        {
            dir = folder;
            key.SetColorKey(Color.FromArgb(255, 0, 255), Color.FromArgb(255, 0, 255));
        }

        public static Bitmap Get(string name)
        {
            Bitmap b;
            if (cache.TryGetValue(name, out b)) return b;
            b = null;
            try
            {
                if (dir != null)
                {
                    string f = Path.Combine(dir, name + ".bmp");
                    if (File.Exists(f)) b = new Bitmap(f);
                }
            }
            catch (Exception) { b = null; }
            cache[name] = b;
            return b;
        }

        // rysuje grafike z lewym gornym rogiem w (x, y); false = brak grafiki
        public static bool Has(string name) { return Get(name) != null; }

        public static bool Draw(Graphics g, string name, int x, int y)
        {
            Bitmap b = Get(name);
            if (b == null) return false;
            g.DrawImage(b, new Rectangle(x, y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, key);
            return true;
        }

        // rysuje wysrodkowana w punkcie (cx, cy)
        public static bool DrawCentered(Graphics g, string name, int cx, int cy)
        {
            Bitmap b = Get(name);
            if (b == null) return false;
            return Draw(g, name, cx - b.Width / 2, cy - b.Height / 2);
        }
    }
}
