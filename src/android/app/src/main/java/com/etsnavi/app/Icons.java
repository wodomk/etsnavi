package com.etsnavi.app;

import android.graphics.Path;

import static com.etsnavi.app.G.argb;
import static com.etsnavi.app.G.rgb;
import static com.etsnavi.app.G.WHITE;
import static com.etsnavi.app.G.BLACK;

// Wektorowe ikony, strzalki manewrow i pasow, znaki, POI: ostre w kazdej rozdzielczosci (zamiast gfx/*.bmp z WinCE).
final class Icons {
    private Icons() { }

    // ---- motyw ----
    static final int BG = rgb(13, 18, 29), CARD = rgb(29, 38, 58), CARD_HI = rgb(40, 52, 78), CARD_PRESSED = rgb(52, 70, 106),
            CARD_ON = rgb(22, 70, 58), TEXT = rgb(236, 241, 250), TEXT_DIM = rgb(138, 152, 178), ACCENT = rgb(64, 150, 255),
            GREEN = rgb(64, 214, 140), AMBER = rgb(255, 190, 70), RED = rgb(240, 74, 64), ORANGE = rgb(255, 146, 30),
            PANEL = argb(232, 20, 27, 42), PANEL_LINE = argb(60, 255, 255, 255);

    private static final Path p = new Path();

    /** grot strzalki: czubek w (x, y), kierunek (dx, dy) znormalizowany */
    static void head(G g, int color, float x, float y, float dx, float dy, float len, float half) {
        float nx = -dy, ny = dx;
        float bx = x - dx * len, by = y - dy * len;
        p.rewind();
        p.moveTo(x, y);
        p.lineTo(bx + nx * half, by + ny * half);
        p.lineTo(bx - nx * half, by - ny * half);
        p.close();
        g.c.drawPath(p, g.fill(color));
    }

    // ---- strzalki manewrow w kwadracie o boku s, srodek (cx, cy) ----
    static void maneuver(G g, String type, float cx, float cy, float s, int color, int ghost) {
        float x0 = cx - s / 2, y0 = cy - s / 2;
        float w = s * 0.13f;                  // grubosc trzonu
        float hl = s * 0.22f, hh = s * 0.19f; // grot
        if (type.equals("F")) { flag(g, cx - s * 0.22f, cy - s * 0.32f, s * 0.11f); return; }
        if (type.startsWith("O")) { roundabout(g, type.substring(1), cx, cy, s, color, ghost); return; }
        boolean mirror = type.equals("L") || type.equals("SL") || type.equals("KL");
        float m = mirror ? -1 : 1;
        Path q = g.path;
        q.rewind();
        switch (type) {
            case "R": case "L": {
                float sx = cx - m * s * 0.14f;
                q.moveTo(sx, y0 + s * 0.92f);
                q.lineTo(sx, cy + s * 0.02f);
                q.quadTo(sx, cy - s * 0.14f, sx + m * s * 0.16f, cy - s * 0.14f);
                q.lineTo(cx + m * s * 0.22f, cy - s * 0.14f);
                g.strokePath(color, w);
                head(g, color, cx + m * s * 0.42f, cy - s * 0.14f, m, 0, hl, hh);
                return;
            }
            case "SR": case "SL": case "KR": case "KL": {
                boolean keep = type.startsWith("K");
                float sx = cx - m * s * 0.08f;
                if (keep) {    // druga galaz (nie nasza) na szaro
                    Path z = new Path();
                    z.moveTo(sx, cy + s * 0.05f);
                    z.quadTo(sx, cy - s * 0.15f, sx - m * s * 0.12f, y0 + s * 0.14f);
                    g.c.drawPath(z, g.stroke(ghost, w * 0.8f));
                }
                q.moveTo(sx, y0 + s * 0.92f);
                q.lineTo(sx, cy + s * 0.05f);
                q.quadTo(sx, cy - s * 0.08f, sx + m * s * 0.16f, cy - s * 0.22f);
                g.strokePath(color, w);
                float d = 0.7071f;
                head(g, color, sx + m * s * 0.34f, cy - s * 0.40f, m * d, -d, hl, hh);
                return;
            }
            case "U": {
                float r = s * 0.17f;
                q.moveTo(cx + r, y0 + s * 0.92f);
                q.lineTo(cx + r, cy - s * 0.12f);
                q.arcTo(new android.graphics.RectF(cx - r, cy - s * 0.12f - r, cx + r, cy - s * 0.12f + r), 0, -180, false);
                q.lineTo(cx - r, cy + s * 0.08f);
                g.strokePath(color, w);
                head(g, color, cx - r, cy + s * 0.30f, 0, 1, hl, hh);
                return;
            }
            default: {
                q.moveTo(cx, y0 + s * 0.92f);
                q.lineTo(cx, y0 + s * 0.28f);
                g.strokePath(color, w);
                head(g, color, cx, y0 + s * 0.06f, 0, -1, hl, hh);
            }
        }
    }

    // rondo: ruch przeciwnie do zegara (prawostronny), 1. zjazd w prawo
    private static void roundabout(G g, String nr, float cx, float cy, float s, int color, int ghost) {
        float r = s * 0.2f, ccy = cy - s * 0.06f, w = s * 0.11f;
        g.ring(ghost, w * 0.9f, cx, ccy, r);
        g.line(color, w, cx, cy + s * 0.46f, cx, ccy + r);
        int n = 0;
        try { n = Integer.parseInt(nr); } catch (Exception ignored) { }
        if (n <= 0) { g.ring(color, w, cx, ccy, r); return; }
        double ang = n == 1 ? 90 : n == 2 ? 0 : n == 3 ? -90 : -150;     // 0 = do gory
        // luk od wjazdu (dol, 90 st. w ukladzie Androida) przeciwnie do zegara do zjazdu
        float exitAndroid = (float) (ang - 90);                           // uklad drawArc: 0 = prawo, rosnie zgodnie z zegarem
        float sweep = exitAndroid - 90;
        while (sweep > 0) sweep -= 360;
        g.arc(color, w, cx, ccy, r, 90, sweep);
        double a = Math.toRadians(ang);
        float dx = (float) Math.sin(a), dy = (float) -Math.cos(a);
        float ex = cx + dx * r, ey = ccy + dy * r;
        g.line(color, w, ex, ey, ex + dx * s * 0.12f, ey + dy * s * 0.12f);
        head(g, color, ex + dx * s * 0.30f, ey + dy * s * 0.30f, dx, dy, s * 0.2f, s * 0.17f);
        G.Font f = G.Font.bold(s * 0.2f);
        g.textMid(Integer.toString(n), f, color, cx, ccy);
    }

    static void flag(G g, float x, float y, float cell) {
        g.fillRect(WHITE, x - cell * 0.35f, y, cell * 0.35f, cell * 6);
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 4; c++)
                g.fillRect(((r + c) & 1) == 0 ? BLACK : WHITE, x + c * cell, y + r * cell, cell, cell);
    }

    // ---- pasy ruchu ----
    static void lane(G g, int branch, float cx, float bottom, float s, int color) {
        float w = s * 0.11f, hl = s * 0.2f, hh = s * 0.17f;
        float top = bottom - s;
        if (branch == 4 || branch == 14) {
            float m = branch == 4 ? -1 : 1, r = s * 0.16f;
            Path q = g.path;
            q.rewind();
            q.moveTo(cx - m * r, bottom);
            q.lineTo(cx - m * r, top + s * 0.4f);
            q.arcTo(new android.graphics.RectF(cx - r, top + s * 0.4f - r, cx + r, top + s * 0.4f + r), m < 0 ? 0 : 180, m < 0 ? -180 : 180, false);
            q.lineTo(cx + m * r, top + s * 0.55f);
            g.strokePath(color, w);
            head(g, color, cx + m * r, top + s * 0.78f, 0, 1, hl, hh);
            return;
        }
        double a;
        switch (branch) {
            case 1: a = -40; break;
            case 2: a = -90; break;
            case 3: a = -135; break;
            case 11: a = 40; break;
            case 12: a = 90; break;
            case 13: a = 135; break;
            default: a = 0;
        }
        if (a == 0) {
            g.line(color, w, cx, bottom, cx, top + s * 0.28f);
            head(g, color, cx, top + s * 0.06f, 0, -1, hl, hh);
            return;
        }
        double r = Math.toRadians(a);
        float dx = (float) Math.sin(r), dy = (float) -Math.cos(r);
        float my = top + s * 0.52f;
        float ex = cx + dx * s * 0.2f, ey = my + dy * s * 0.2f;
        Path q = g.path;
        q.rewind();
        q.moveTo(cx, bottom);
        q.lineTo(cx, my);
        q.lineTo(ex, ey);
        g.strokePath(color, w);
        head(g, color, ex + dx * s * 0.2f, ey + dy * s * 0.2f, dx, dy, hl, hh);
    }

    // ---- znak ograniczenia predkosci ----
    static void limit(G g, int kmh, float cx, float cy, float r) {
        g.circle(argb(70, 0, 0, 0), cx, cy + 2, r + 1);
        g.circle(WHITE, cx, cy, r);
        g.ring(rgb(214, 32, 32), r * 0.2f, cx, cy, r * 0.88f);
        String s = Integer.toString(kmh);
        G.Font f = G.Font.condBold(s.length() >= 3 ? r * 0.78f : r * 0.95f);
        g.textMid(s, f, BLACK, cx, cy);
    }

    // ---- POI na mapie ----
    static final int[] POI_COLORS = { 0, rgb(150, 90, 210), rgb(36, 170, 90), rgb(40, 110, 220), rgb(120, 128, 140), rgb(220, 130, 30),
            rgb(170, 115, 60), rgb(200, 64, 64), rgb(40, 160, 160), rgb(210, 170, 30), rgb(40, 130, 220), rgb(110, 110, 120) };
    private static final String[] POI_LETTER = { "", "", "", "P", "S", "D", "G", "W", "R", "V", "", "•" };
    private static final G.Font POI_FONT = G.Font.bold(15);

    static void poi(G g, int kind, float cx, float cy) {
        float h = 13;
        int col = POI_COLORS[kind < POI_COLORS.length ? kind : 11];
        g.round(argb(90, 0, 0, 0), cx - h, cy - h + 2, 2 * h, 2 * h, 7);
        g.round(WHITE, cx - h, cy - h, 2 * h, 2 * h, 7);
        g.round(col, cx - h + 2, cy - h + 2, 2 * h - 4, 2 * h - 4, 5.5f);
        switch (kind) {
            case 1:      // firma: budynek
                g.fillRect(WHITE, cx - 7, cy - 3, 14, 9);
                g.fillPoly(WHITE, new float[] { cx - 8, cy - 3, cx, cy - 9, cx + 8, cy - 3 }, 3);
                g.fillRect(col, cx - 2, cy + 1, 4, 5);
                break;
            case 2:      // stacja paliw: dystrybutor
                g.round(WHITE, cx - 7, cy - 8, 10, 16, 2);
                g.fillRect(col, cx - 5, cy - 6, 6, 5);
                g.line(WHITE, 2, cx + 3, cy - 5, cx + 7, cy - 2);
                g.line(WHITE, 2, cx + 7, cy - 2, cx + 7, cy + 5);
                break;
            case 10:     // prom / pociag: fala
                Path q = g.path;
                q.rewind();
                q.moveTo(cx - 8, cy + 1);
                q.quadTo(cx - 4, cy - 5, cx, cy + 1);
                q.quadTo(cx + 4, cy + 7, cx + 8, cy + 1);
                g.strokePath(WHITE, 2.5f);
                g.fillRect(WHITE, cx - 6, cy - 8, 12, 5);
                break;
            default:
                g.textMid(POI_LETTER[kind < POI_LETTER.length ? kind : 11], POI_FONT, WHITE, cx, cy);
        }
    }

    // ---- znacznik ciezarowki: strzalka z obwodka i cieniem ----
    static void truck(G g, float cx, float cy, float s) {
        g.glow(argb(90, 255, 160, 40), cx, cy, s * 2.2f);
        float[] sh = { cx, cy - s + 3, cx + s * 0.78f, cy + s * 0.9f + 3, cx, cy + s * 0.45f + 3, cx - s * 0.78f, cy + s * 0.9f + 3 };
        g.fillPoly(argb(110, 0, 0, 0), sh, 4);
        float[] t = { cx, cy - s, cx + s * 0.78f, cy + s * 0.9f, cx, cy + s * 0.45f, cx - s * 0.78f, cy + s * 0.9f };
        g.fillPoly(ORANGE, t, 4);
        float[] hi = { cx, cy - s, cx, cy + s * 0.45f, cx - s * 0.78f, cy + s * 0.9f };
        g.fillPoly(rgb(255, 178, 80), hi, 3);
        g.drawPoly(WHITE, s * 0.13f, t, 4);
    }

    // ---- ikony menu (kwadrat s, srodek cx, cy) ----
    static void menuTruck(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        g.round(c, cx - 4.6f * u, cy - 3 * u, 5.6f * u, 4.4f * u, u * 0.6f);
        g.round(c, cx + 1.4f * u, cy - 1.6f * u, 3.2f * u, 3 * u, u * 0.6f);
        g.fillRect(Icons.CARD, cx + 2.2f * u, cy - 1 * u, 1.6f * u, 1.1f * u);
        g.fillRect(c, cx - 4.6f * u, cy + 1.6f * u, 9.2f * u, 0.9f * u);
        for (float x : new float[] { -3, 0.2f, 3.2f }) { g.circle(c, cx + x * u, cy + 3 * u, 1.2f * u); g.circle(Icons.CARD, cx + x * u, cy + 3 * u, 0.5f * u); }
    }

    static void menuGauge(G g, float cx, float cy, float s, int c) {
        float r = s * 0.4f;
        g.arc(c, s * 0.08f, cx, cy + s * 0.08f, r, 150, 240);
        double a = Math.toRadians(-35);
        g.line(c, s * 0.07f, cx, cy + s * 0.08f, cx + (float) Math.cos(a) * r * 0.75f, cy + s * 0.08f + (float) Math.sin(a) * r * 0.75f);
        g.circle(c, cx, cy + s * 0.08f, s * 0.07f);
    }

    static void menuFlag(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        g.fillRect(c, cx - 3.6f * u, cy - 4 * u, 0.8f * u, 8.5f * u);
        for (int r = 0; r < 3; r++)
            for (int k = 0; k < 4; k++)
                if (((r + k) & 1) == 0) g.fillRect(c, cx - 2.8f * u + k * 1.6f * u, cy - 4 * u + r * 1.6f * u, 1.6f * u, 1.6f * u);
        g.c.drawRect(cx - 2.8f * u, cy - 4 * u, cx + 3.6f * u, cy + 0.8f * u, g.stroke(c, u * 0.35f));
    }

    static void menuGear(G g, float cx, float cy, float s, int c) {
        float r = s * 0.3f;
        for (int i = 0; i < 8; i++) {
            double a = Math.PI / 4 * i;
            g.line(c, s * 0.13f, cx + (float) Math.cos(a) * r, cy + (float) Math.sin(a) * r,
                    cx + (float) Math.cos(a) * r * 1.38f, cy + (float) Math.sin(a) * r * 1.38f);
        }
        g.ring(c, s * 0.12f, cx, cy, r);
    }

    static void menuSpeaker(G g, float cx, float cy, float s, int c, boolean muted) {
        float u = s / 10;
        g.round(c, cx - 4.2f * u, cy - 1.6f * u, 2.4f * u, 3.2f * u, u * 0.4f);
        g.fillPoly(c, new float[] { cx - 2.2f * u, cy - 1.6f * u, cx + 0.8f * u, cy - 4 * u, cx + 0.8f * u, cy + 4 * u, cx - 2.2f * u, cy + 1.6f * u }, 4);
        if (muted) {
            g.line(RED, u * 0.8f, cx + 2.2f * u, cy - 2 * u, cx + 5.2f * u, cy + 2 * u);
            g.line(RED, u * 0.8f, cx + 2.2f * u, cy + 2 * u, cx + 5.2f * u, cy - 2 * u);
        } else {
            g.arc(c, u * 0.7f, cx + 0.8f * u, cy, 2.4f * u, -45, 90);
            g.arc(c, u * 0.7f, cx + 0.8f * u, cy, 4.4f * u, -45, 90);
        }
    }

    static void menuMap(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        float[] t = { cx, cy - 4.2f * u, cx + 3.4f * u, cy + 4 * u, cx, cy + 2.2f * u, cx - 3.4f * u, cy + 4 * u };
        g.fillPoly(c, t, 4);
    }

    static void menuUsb(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        g.round(c, cx - 2.2f * u, cy - 4.5f * u, 4.4f * u, 4.5f * u, u * 0.5f);
        g.fillRect(Icons.CARD, cx - 1.2f * u, cy - 3.5f * u, 0.8f * u, 1.2f * u);
        g.fillRect(Icons.CARD, cx + 0.4f * u, cy - 3.5f * u, 0.8f * u, 1.2f * u);
        g.round(c, cx - 1.4f * u, cy, 2.8f * u, 2 * u, u * 0.4f);
        g.line(c, u * 0.8f, cx, cy + 2 * u, cx, cy + 4.6f * u);
    }

    static void menuWifi(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        for (int i = 1; i <= 3; i++) g.arc(c, u * 0.8f, cx, cy + 3.4f * u, i * 2.3f * u, 225, 90);
        g.circle(c, cx, cy + 3.4f * u, 0.9f * u);
    }

    static void menuPower(G g, float cx, float cy, float s, int c) {
        float r = s * 0.32f;
        g.arc(c, s * 0.08f, cx, cy + s * 0.03f, r, -60, 300);
        g.line(c, s * 0.08f, cx, cy - s * 0.38f, cx, cy - s * 0.02f);
    }

    static void menuView3d(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        float[] q = { cx - 2 * u, cy - 3.5f * u, cx + 2 * u, cy - 3.5f * u, cx + 4.5f * u, cy + 3.5f * u, cx - 4.5f * u, cy + 3.5f * u };
        g.drawPoly(c, u * 0.7f, q, 4);
        g.line(c, u * 0.5f, cx, cy - 3.5f * u, cx, cy + 3.5f * u);
        g.line(c, u * 0.5f, cx - 3.2f * u, cy, cx + 3.2f * u, cy);
    }

    static void menuChart(G g, float cx, float cy, float s, int c) {
        float u = s / 10;
        g.round(c, cx - 4 * u, cy + 0.5f * u, 2 * u, 3.5f * u, u * 0.4f);
        g.round(c, cx - 1 * u, cy - 2 * u, 2 * u, 6 * u, u * 0.4f);
        g.round(c, cx + 2 * u, cy - 4 * u, 2 * u, 8 * u, u * 0.4f);
    }

    static void hamburger(G g, float cx, float cy, float s, int c) {
        for (int i = -1; i <= 1; i++) g.line(c, s * 0.1f, cx - s * 0.32f, cy + i * s * 0.25f, cx + s * 0.32f, cy + i * s * 0.25f);
    }

    static void backArrow(G g, float cx, float cy, float s, int c) {
        g.line(c, s * 0.11f, cx + s * 0.3f, cy, cx - s * 0.2f, cy);
        Path q = g.path;
        q.rewind();
        q.moveTo(cx + s * 0.02f, cy - s * 0.28f);
        q.lineTo(cx - s * 0.28f, cy);
        q.lineTo(cx + s * 0.02f, cy + s * 0.28f);
        g.strokePath(c, s * 0.11f);
    }

    static void chevron(G g, float cx, float cy, float s, int c, boolean right) {
        float m = right ? 1 : -1;
        Path q = g.path;
        q.rewind();
        q.moveTo(cx - m * s * 0.12f, cy - s * 0.25f);
        q.lineTo(cx + m * s * 0.13f, cy);
        q.lineTo(cx - m * s * 0.12f, cy + s * 0.25f);
        g.strokePath(c, s * 0.09f);
    }

    static void plusMinus(G g, float cx, float cy, float s, int c, boolean plus) {
        g.line(c, s * 0.12f, cx - s * 0.3f, cy, cx + s * 0.3f, cy);
        if (plus) g.line(c, s * 0.12f, cx, cy - s * 0.3f, cx, cy + s * 0.3f);
    }

    static void logo(G g, float cx, float cy, float r) {
        g.glow(argb(110, 64, 150, 255), cx, cy, r * 1.6f);
        g.circle(rgb(24, 64, 140), cx, cy, r);
        g.ring(ACCENT, r * 0.08f, cx, cy, r * 0.96f);
        truck(g, cx, cy + r * 0.06f, r * 0.5f);
    }
}
