// Podglad europe.bin na PC: rysuje kwadrat mapy wokol punktu do PNG (polnoc u gory).
// MapPreview.exe <europe.bin> <x> <y_polnoc> <promien_m> <out.png>
using System;
using System.Drawing;
using System.IO;
using System.Text;

static class MapPreview
{
    static int Main(string[] a)
    {
        string file = a[0];
        float cx = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
        float cy = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
        float r = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
        const int S = 1000;
        float sc = S / (2 * r);
        var bmp = new Bitmap(S, S);
        var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(28, 32, 38));
        Color[] col = { Color.Black, Color.FromArgb(225, 135, 40), Color.FromArgb(205, 190, 90), Color.FromArgb(110, 116, 128),
                        Color.FromArgb(110, 116, 128), Color.FromArgb(60, 120, 200), Color.FromArgb(85, 85, 95), Color.FromArgb(44, 49, 57) };
        float[] wid = { 1, 4, 3, 2, 2, 1, 1, 1 };
        int[] order = { 7, 6, 5, 3, 4, 2, 1 };

        byte[] all = File.ReadAllBytes(file);
        int T = BitConverter.ToUInt16(all, 6), n = BitConverter.ToInt32(all, 8);
        var labels = new System.Collections.Generic.List<Tuple<int, PointF, string>>();
        foreach (int cls in order)
            for (int i = 0; i < n; i++)
            {
                int h = 12 + i * 12;
                int tx = BitConverter.ToInt16(all, h), ty = BitConverter.ToInt16(all, h + 2);
                if ((tx + 1) * T < cx - r - T || tx * T > cx + r + T || (ty + 1) * T < cy - r - T || ty * T > cy + r + T) continue;
                int p = (int)BitConverter.ToUInt32(all, h + 4);
                int nl = BitConverter.ToUInt16(all, p); p += 2;
                for (int k = 0; k < nl; k++)
                {
                    int c = all[p], fl = all[p + 1], np = BitConverter.ToUInt16(all, p + 2); p += 4;
                    var pts = new PointF[np];
                    for (int j = 0; j < np; j++, p += 4)
                    {
                        float x = tx * T + BitConverter.ToInt16(all, p), y = ty * T + BitConverter.ToInt16(all, p + 2);
                        pts[j] = new PointF(S / 2 + (x - cx) * sc, S / 2 - (y - cy) * sc);
                    }
                    if (c != cls || np < 2) continue;
                    if (fl == 0) g.DrawLines(new Pen(col[c], wid[c]), pts);
                    else if (np > 2) g.FillPolygon(new SolidBrush(fl == 2 ? Color.FromArgb(28, 32, 38) : col[c]), pts);
                }
                if (cls != 1) continue;
                int nb = BitConverter.ToUInt16(all, p); p += 2;
                for (int k = 0; k < nb; k++)
                {
                    int kind = all[p]; float x = tx * T + BitConverter.ToInt16(all, p + 2), y = ty * T + BitConverter.ToInt16(all, p + 4);
                    int len = all[p + 6]; string s = Encoding.UTF8.GetString(all, p + 7, len); p += 7 + len;
                    labels.Add(Tuple.Create(kind, new PointF(S / 2 + (x - cx) * sc, S / 2 - (y - cy) * sc), s));
                }
            }
        var f = new Font("Tahoma", 9, FontStyle.Bold);
        foreach (var l in labels)
        {
            if (l.Item1 == 0) g.DrawString(l.Item3, new Font("Tahoma", 14, FontStyle.Bold), Brushes.White, l.Item2);
            else { g.FillRectangle(l.Item1 == 2 ? Brushes.Green : l.Item1 == 3 ? Brushes.RoyalBlue : Brushes.MediumPurple, l.Item2.X - 4, l.Item2.Y - 4, 8, 8);
                   if (l.Item1 == 1) g.DrawString(l.Item3, f, Brushes.Silver, l.Item2.X + 5, l.Item2.Y - 6); }
        }
        bmp.Save(a[4], System.Drawing.Imaging.ImageFormat.Png);
        return 0;
    }
}
