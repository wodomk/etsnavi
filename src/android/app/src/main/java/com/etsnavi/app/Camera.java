package com.etsnavi.app;

import com.etsnavi.app.Model.Telemetry;

// Kamera jednej klatki mapy (liczona w watku GL, czytana przez warstwe paneli).
// Projekcja jak w src/device/etsnavi/MainForm.cs (Proj), w pikselach logicznych (wysokosc 600).
final class Camera {
    static final float Z = 2.0f;                  // piksele logiczne na piksel WinCE
    static final float CAMD = 420f * Z, SQUASH = 0.42f;

    final Telemetry t;                            // telemetria z wygladzona pozycja i kursem (t.x, t.y = ciezarowka)
    final float x, y, fx, fy, scale, tilt, cx, cy, W, H;   // x, y = punkt swiata w (cx, cy) ekranu
    final float overview;                         // 0 = jazda, 1 = podglad calej trasy
    float sx, sy;                                  // wynik proj() (tylko watek UI)

    Camera(Telemetry t, float x, float y, float scale, float tilt, float cx, float cy, float W, float H, float overview) {
        this.t = t;
        this.x = x; this.y = y; this.overview = overview;
        double h = Math.toRadians(t.heading);
        fx = (float) Math.sin(h); fy = (float) Math.cos(h);
        this.scale = scale; this.tilt = tilt; this.cx = cx; this.cy = cy; this.W = W; this.H = H;
    }

    /** px/m przy ciezarowce */
    float pxPerM() { return scale * Z; }

    void proj(float wx, float wy) {
        float dx = wx - x, dy = wy - y, sc = scale * Z;
        float r = (dx * fy - dy * fx) * sc, f = (dx * fx + dy * fy) * sc;
        float z = CAMD + f * tilt;
        if (z < 70 * Z) z = 70 * Z;
        float p = CAMD / z;
        sx = cx + r * p;
        sy = cy - f * p * (1 - SQUASH * tilt);
    }
}
