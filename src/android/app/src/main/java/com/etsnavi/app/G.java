package com.etsnavi.app;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.DashPathEffect;
import android.graphics.LinearGradient;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RadialGradient;
import android.graphics.RectF;
import android.graphics.Shader;
import android.graphics.Typeface;

// Nakladka na Canvas: wspolrzedne logiczne (wysokosc 600), skalowanie do ekranu robi macierz Canvasa.
// Tekst: (x, y) = lewy gorny rog linii.
final class G {
    static final class Font {
        final float px;
        final Typeface tf;
        Font(float px, String family, int style) {
            this.px = px;
            tf = Typeface.create(family, style);
        }
        private Font(float px, Typeface tf) { this.px = px; this.tf = tf; }
        private final java.util.HashMap<Integer, Font> sizes = new java.util.HashMap<>();
        /** ten sam krój w innym rozmiarze (pamiętany) */
        Font size(float p) {
            int key = Math.round(p * 2);
            Font f = sizes.get(key);
            if (f == null) { f = new Font(key / 2f, tf); sizes.put(key, f); }
            return f;
        }
        static Font bold(float px) { return new Font(px, "sans-serif", Typeface.BOLD); }
        static Font regular(float px) { return new Font(px, "sans-serif", Typeface.NORMAL); }
        static Font light(float px) { return new Font(px, "sans-serif-light", Typeface.NORMAL); }
        static Font cond(float px) { return new Font(px, "sans-serif-condensed", Typeface.NORMAL); }
        static Font condBold(float px) { return new Font(px, "sans-serif-condensed", Typeface.BOLD); }
    }

    static final class Box {
        float x, y, w, h;
        static final Box EMPTY = new Box(0, 0, 0, 0);
        Box(float x, float y, float w, float h) { this.x = x; this.y = y; this.w = w; this.h = h; }
        boolean contains(float px, float py) { return w > 0 && px >= x && px < x + w && py >= y && py < y + h; }
        float right() { return x + w; }
        float bottom() { return y + h; }
        float cx() { return x + w / 2; }
        float cy() { return y + h / 2; }
    }

    static int rgb(int r, int g, int b) { return 0xff000000 | (r << 16) | (g << 8) | b; }
    static int argb(int a, int r, int g, int b) { return (a << 24) | (r << 16) | (g << 8) | b; }
    static int alpha(int color, int a) { return (color & 0x00ffffff) | (a << 24); }

    static final int WHITE = 0xffffffff, BLACK = 0xff000000;

    Canvas c;
    final Path path = new Path();
    private final Paint ps = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint pf = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint pt = new Paint(Paint.ANTI_ALIAS_FLAG | Paint.SUBPIXEL_TEXT_FLAG);
    private final Paint pb = new Paint(Paint.FILTER_BITMAP_FLAG | Paint.ANTI_ALIAS_FLAG);
    private final Paint pg = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF rf = new RectF();
    private final Paint.FontMetrics fm = new Paint.FontMetrics();
    private final DashPathEffect dash = new DashPathEffect(new float[] { 10, 8 }, 0);

    G() {
        ps.setStyle(Paint.Style.STROKE);
        ps.setStrokeJoin(Paint.Join.ROUND);
        ps.setStrokeCap(Paint.Cap.ROUND);
        pf.setStyle(Paint.Style.FILL);
        pg.setStyle(Paint.Style.FILL);
    }

    void setAntiAlias(boolean on) { ps.setAntiAlias(on); pf.setAntiAlias(on); }

    Paint stroke(int color, float w) { ps.setColor(color); ps.setStrokeWidth(w); ps.setPathEffect(null); ps.setStrokeCap(Paint.Cap.ROUND); return ps; }
    Paint fill(int color) { pf.setColor(color); return pf; }

    void clear(int color) { c.drawColor(color); }

    void line(int color, float w, float x1, float y1, float x2, float y2) { c.drawLine(x1, y1, x2, y2, stroke(color, w)); }

    private void build(float[] xy, int n, boolean close) {
        path.rewind();
        path.moveTo(xy[0], xy[1]);
        for (int i = 1; i < n; i++) path.lineTo(xy[2 * i], xy[2 * i + 1]);
        if (close) path.close();
    }

    void lines(int color, float w, float[] xy, int n) {
        if (n < 2) return;
        build(xy, n, false);
        c.drawPath(path, stroke(color, w));
    }

    void dashed(int color, float w, float[] xy, int n) {
        if (n < 2) return;
        build(xy, n, false);
        Paint p = stroke(color, w);
        p.setStrokeCap(Paint.Cap.BUTT);
        p.setPathEffect(dash);
        c.drawPath(path, p);
        p.setPathEffect(null);
        p.setStrokeCap(Paint.Cap.ROUND);
    }

    void fillPoly(int color, float[] xy, int n) {
        if (n < 3) return;
        build(xy, n, true);
        c.drawPath(path, fill(color));
    }

    void drawPoly(int color, float w, float[] xy, int n) {
        if (n < 2) return;
        build(xy, n, true);
        c.drawPath(path, stroke(color, w));
    }

    void fillPath(int color) { c.drawPath(path, fill(color)); }
    void strokePath(int color, float w) { c.drawPath(path, stroke(color, w)); }

    void fillRect(int color, float x, float y, float w, float h) { c.drawRect(x, y, x + w, y + h, fill(color)); }
    void fillRect(int color, Box r) { fillRect(color, r.x, r.y, r.w, r.h); }

    void round(int color, float x, float y, float w, float h, float r) { rf.set(x, y, x + w, y + h); c.drawRoundRect(rf, r, r, fill(color)); }
    void round(int color, Box b, float r) { round(color, b.x, b.y, b.w, b.h, r); }

    void roundStroke(int color, float sw, Box b, float r) {
        rf.set(b.x + sw / 2, b.y + sw / 2, b.right() - sw / 2, b.bottom() - sw / 2);
        c.drawRoundRect(rf, r, r, stroke(color, sw));
    }

    /** panel z miekkim cieniem (dwie przesuniete warstwy zamiast drogiego rozmycia) */
    void panel(int color, Box b, float r) {
        round(0x22000000, b.x - 1, b.y + 3, b.w + 2, b.h + 4, r + 2);
        round(0x30000000, b.x, b.y + 1.5f, b.w, b.h + 1.5f, r);
        round(color, b, r);
    }

    void gradRound(Box b, float r, int top, int bottom) {
        pg.setShader(new LinearGradient(0, b.y, 0, b.bottom(), top, bottom, Shader.TileMode.CLAMP));
        rf.set(b.x, b.y, b.right(), b.bottom());
        c.drawRoundRect(rf, r, r, pg);
        pg.setShader(null);
    }

    void grad(Box b, int top, int bottom) {
        if (b.h <= 0 || b.w <= 0) return;
        pg.setShader(new LinearGradient(0, b.y, 0, b.bottom(), top, bottom, Shader.TileMode.CLAMP));
        c.drawRect(b.x, b.y, b.right(), b.bottom(), pg);
        pg.setShader(null);
    }

    void glow(int color, float cx, float cy, float r) {
        pg.setShader(new RadialGradient(cx, cy, r, color, color & 0x00ffffff, Shader.TileMode.CLAMP));
        c.drawCircle(cx, cy, r, pg);
        pg.setShader(null);
    }

    void circle(int color, float cx, float cy, float r) { c.drawCircle(cx, cy, r, fill(color)); }
    void ring(int color, float sw, float cx, float cy, float r) { c.drawCircle(cx, cy, r, stroke(color, sw)); }

    void arc(int color, float sw, float cx, float cy, float r, float start, float sweep) {
        rf.set(cx - r, cy - r, cx + r, cy + r);
        Paint p = stroke(color, sw);
        c.drawArc(rf, start, sweep, false, p);
    }

    void fillEllipse(int color, float x, float y, float w, float h) { rf.set(x, y, x + w, y + h); c.drawOval(rf, fill(color)); }

    private Paint font(Font f, int color) {
        pt.setTypeface(f.tf);
        pt.setTextSize(f.px);
        pt.setColor(color);
        pt.setStyle(Paint.Style.FILL);
        return pt;
    }

    float textW(String s, Font f) { return s == null ? 0 : font(f, WHITE).measureText(s); }

    float textH(Font f) { font(f, WHITE).getFontMetrics(fm); return fm.descent - fm.ascent; }

    /** wysokosc wielkich liter (do srodkowania liczb w pionie) */
    float capH(Font f) { return f.px * 0.71f; }

    void text(String s, Font f, int color, float x, float y) {
        if (s == null || s.length() == 0) return;
        Paint p = font(f, color);
        p.getFontMetrics(fm);
        c.drawText(s, x, y - fm.ascent, p);
    }

    /** tekst na linii bazowej */
    void textBase(String s, Font f, int color, float x, float baseline) {
        if (s == null || s.length() == 0) return;
        c.drawText(s, x, baseline, font(f, color));
    }

    /** tekst wysrodkowany w poziomie, liczby wysrodkowane w pionie wokol cy */
    void textMid(String s, Font f, int color, float cx, float cy) {
        if (s == null || s.length() == 0) return;
        Paint p = font(f, color);
        c.drawText(s, cx - p.measureText(s) / 2, cy + capH(f) / 2, p);
    }

    /** tekst z obwodka (napisy na mapie) */
    void textHalo(String s, Font f, int color, int halo, float x, float y) {
        if (s == null || s.length() == 0) return;
        Paint p = font(f, halo);
        p.getFontMetrics(fm);
        p.setStyle(Paint.Style.STROKE);
        p.setStrokeWidth(Math.max(3, f.px * 0.22f));
        p.setStrokeJoin(Paint.Join.ROUND);
        c.drawText(s, x, y - fm.ascent, p);
        p.setStyle(Paint.Style.FILL);
        p.setColor(color);
        c.drawText(s, x, y - fm.ascent, p);
    }

    void textRect(String s, Font f, int color, float x, float y, float w, float h) {
        if (s == null || s.length() == 0) return;
        Paint p = font(f, color);
        p.getFontMetrics(fm);
        float lh = (fm.descent - fm.ascent) * 1.1f;
        c.save();
        c.clipRect(x, y, x + w, y + h);
        float yy = y;
        for (String para : s.split("\n")) {
            String rest = para;
            while (rest.length() > 0) {
                int n = p.breakText(rest, true, w, null);
                if (n <= 0) n = 1;
                if (n < rest.length()) {
                    int sp = rest.lastIndexOf(' ', n);
                    if (sp > 0) n = sp;
                }
                c.drawText(rest.substring(0, n).trim(), x, yy - fm.ascent, p);
                rest = rest.substring(n).trim();
                yy += lh;
                if (yy > y + h) break;
            }
        }
        c.restore();
    }

    void clip(float x, float y, float w, float h) { c.save(); c.clipRect(x, y, x + w, y + h); }
    void unclip() { c.restore(); }

    void bitmap(Bitmap b, float x, float y, float w, float h) {
        rf.set(x, y, x + w, y + h);
        c.drawBitmap(b, null, rf, pb);
    }

    void bitmap(Bitmap b, float x, float y) { bitmap(b, x, y, b.getWidth(), b.getHeight()); }
}
