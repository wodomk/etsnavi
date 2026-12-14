package com.etsnavi.app;

import android.content.Context;
import android.opengl.GLES20;
import android.opengl.GLSurfaceView;

import com.etsnavi.app.MapStore.Tile;
import com.etsnavi.app.MapStore.TileLine;
import com.etsnavi.app.Model.Road;
import com.etsnavi.app.Model.Telemetry;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Map;

import javax.microedition.khronos.egl.EGL10;
import javax.microedition.khronos.egl.EGLConfig;
import javax.microedition.khronos.egl.EGLDisplay;
import javax.microedition.khronos.opengles.GL10;

// Mapa na GPU (OpenGL ES 2.0). Geometria drog powstaje raz na kafelek w metrach (pasy z wektorem rozszerzenia),
// a obrot, zoom i pochylenie 3D robi shader: ta sama projekcja co Camera.proj (jednorodna, w = 1 + f*tilt/CamD).
// Wygladzanie krawedzi: MSAA 4x (na Mali prawie za darmo).
final class MapGL extends GLSurfaceView implements GLSurfaceView.Renderer {
    static volatile Camera cam;               // ostatnia klatka (dla warstwy paneli)
    static volatile boolean show3D = true;
    static volatile int fps, frameMs;
    static volatile boolean msaa;
    static volatile boolean skipOverview;
    static volatile boolean offMap;           // ciezarowka poza mapa z europe.bin
    static volatile String error;             // blad z watku GL (wysyla go warstwa paneli: E|)

    private final MapStore map;
    private float W = 1024;
    private static final float H = 600, M = 14;

    // kolory (noc) jak w panelach
    private static final float[] BG = rgbf(20, 26, 39);
    private static final float[][] CLS = { null, rgbf(245, 162, 68), rgbf(222, 200, 120), rgbf(108, 122, 150), rgbf(108, 122, 150),
            rgbf(70, 130, 210), rgbf(66, 78, 102), rgbf(31, 40, 58) };
    private static final float[][] FILL = { null, rgbf(245, 162, 68), rgbf(222, 200, 120), rgbf(58, 68, 92), rgbf(58, 68, 92), null, null, rgbf(31, 40, 58) };
    private static final float[] CASE = rgbf(9, 12, 20), MOTOR_CASE = rgbf(110, 58, 16);
    private static final float[] ROUTE = rgbf(58, 146, 255), ROUTE_CASE = rgbf(12, 48, 130), ROUTE_HI = { 0.75f, 0.88f, 1f, 0.5f };
    private static final byte[] DRAW_ORDER = { 7, 6, 5, 3, 4, 2, 1 };
    private static final float[] ROAD_M = { 0, 9, 8, 7, 7, 0, 0, 0 };
    private static final float[] ROAD_MIN_PX = { 1, 6, 5, 4, 4, 3, 2, 1 };
    private static final float[] ROAD_FIX_PX = { 0, 0, 0, 0, 0, 3, 2, 1 };

    private static float[] rgbf(int r, int g, int b) { return new float[] { r / 255f, g / 255f, b / 255f, 1 }; }

    MapGL(Context c, MapStore map) {
        super(c);
        this.map = map;
        setEGLContextClientVersion(2);
        setEGLConfigChooser(new Chooser());
        setPreserveEGLContextOnPause(true);
        setRenderer(this);
        setRenderMode(RENDERMODE_CONTINUOUSLY);
    }

    /** RGB888 z MSAA 4x, w razie braku bez MSAA */
    private static final class Chooser implements EGLConfigChooser {
        @Override
        public EGLConfig chooseConfig(EGL10 egl, EGLDisplay d) {
            int[][] tries = {
                    { EGL10.EGL_RED_SIZE, 8, EGL10.EGL_GREEN_SIZE, 8, EGL10.EGL_BLUE_SIZE, 8, EGL10.EGL_RENDERABLE_TYPE, 4,
                            EGL10.EGL_SAMPLE_BUFFERS, 1, EGL10.EGL_SAMPLES, 4, EGL10.EGL_NONE },
                    { EGL10.EGL_RED_SIZE, 8, EGL10.EGL_GREEN_SIZE, 8, EGL10.EGL_BLUE_SIZE, 8, EGL10.EGL_RENDERABLE_TYPE, 4, EGL10.EGL_NONE },
                    { EGL10.EGL_RENDERABLE_TYPE, 4, EGL10.EGL_NONE } };
            for (int i = 0; i < tries.length; i++) {
                EGLConfig[] cfg = new EGLConfig[1];
                int[] n = new int[1];
                if (egl.eglChooseConfig(d, tries[i], cfg, 1, n) && n[0] > 0) { msaa = i == 0; return cfg[0]; }
            }
            throw new IllegalStateException("brak konfiguracji EGL dla OpenGL ES 2");
        }
    }

    // ---------------- shader ----------------
    private static final String VS =
            "attribute vec2 aPos; attribute vec2 aExt;\n" +
            "uniform vec2 uOff; uniform vec2 uF; uniform float uSc; uniform float uTilt; uniform float uCamD; uniform float uSq;\n" +
            "uniform float uHalf; uniform vec2 uC; uniform vec2 uScr;\n" +
            "void main() {\n" +
            "  vec2 d = uOff + aPos + aExt * uHalf;\n" +
            "  float r = (d.x * uF.y - d.y * uF.x) * uSc;\n" +
            "  float f = (d.x * uF.x + d.y * uF.y) * uSc;\n" +
            "  float w = 1.0 + f * uTilt / uCamD;\n" +
            "  vec2 s = vec2(uC.x * w + r, uC.y * w - f * (1.0 - uSq * uTilt));\n" +
            "  gl_Position = vec4(2.0 * s.x / uScr.x - w, w - 2.0 * s.y / uScr.y, 0.0, w);\n" +
            "}\n";
    private static final String FS =
            "precision mediump float; uniform vec4 uColor;\n" +
            "void main() { gl_FragColor = uColor; }\n";

    private int prog, aPos, aExt, uOff, uF, uSc, uTilt, uCamD, uSq, uHalf, uC, uScr, uColor;

    private static int shader(int type, String src) {
        int s = GLES20.glCreateShader(type);
        GLES20.glShaderSource(s, src);
        GLES20.glCompileShader(s);
        int[] ok = new int[1];
        GLES20.glGetShaderiv(s, GLES20.GL_COMPILE_STATUS, ok, 0);
        if (ok[0] == 0) throw new RuntimeException("shader: " + GLES20.glGetShaderInfoLog(s));
        return s;
    }

    @Override
    public void onSurfaceCreated(GL10 unused, EGLConfig config) {
        prog = GLES20.glCreateProgram();
        GLES20.glAttachShader(prog, shader(GLES20.GL_VERTEX_SHADER, VS));
        GLES20.glAttachShader(prog, shader(GLES20.GL_FRAGMENT_SHADER, FS));
        GLES20.glLinkProgram(prog);
        aPos = GLES20.glGetAttribLocation(prog, "aPos");
        aExt = GLES20.glGetAttribLocation(prog, "aExt");
        uOff = GLES20.glGetUniformLocation(prog, "uOff");
        uF = GLES20.glGetUniformLocation(prog, "uF");
        uSc = GLES20.glGetUniformLocation(prog, "uSc");
        uTilt = GLES20.glGetUniformLocation(prog, "uTilt");
        uCamD = GLES20.glGetUniformLocation(prog, "uCamD");
        uSq = GLES20.glGetUniformLocation(prog, "uSq");
        uHalf = GLES20.glGetUniformLocation(prog, "uHalf");
        uC = GLES20.glGetUniformLocation(prog, "uC");
        uScr = GLES20.glGetUniformLocation(prog, "uScr");
        uColor = GLES20.glGetUniformLocation(prog, "uColor");
        // nowy kontekst: stare bufory przepadly
        geo.clear();
        routeVbo = 0; routeSrc = null; simVbo = 0; simSrc = null;
        GLES20.glDisable(GLES20.GL_DEPTH_TEST);
        GLES20.glDisable(GLES20.GL_CULL_FACE);
    }

    @Override
    public void onSurfaceChanged(GL10 unused, int w, int h) {
        GLES20.glViewport(0, 0, w, h);
        W = w * H / h;
    }

    // ---------------- klatka ----------------
    private long lastNs;
    private int frames;
    private long fpsStart;
    private float scale = 0.8f, tilt = 1f, tiltRaw = 1f;

    @Override
    public void onDrawFrame(GL10 unused) {
        long now = System.nanoTime();
        float dt = lastNs == 0 ? 0.016f : Math.min(0.1f, (now - lastNs) / 1e9f);
        lastNs = now;
        GLES20.glClearColor(BG[0], BG[1], BG[2], 1);
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT);

        Telemetry t; float[] route; List<Road> roads;
        synchronized (State.SYNC) {
            t = State.tele == null ? null : State.tele.copy();
            route = State.route; roads = State.roads;
        }
        if (t == null) { cam = null; haveDisp = false; return; }
        smooth(t);
        // zoom w skali logarytmicznej: przyblizanie szybciej niz oddalanie, rowne tempo niezaleznie od fps
        float target = zoomTarget(t);
        float ls = (float) Math.log(scale), lt = (float) Math.log(target);
        ls += (lt - ls) * (1 - (float) Math.pow(lt > ls ? 0.9 : 0.972, dt * 30));
        scale = (float) Math.exp(ls);
        // pochylenie: wartosc dazy wykladniczo, a do kamery idzie przez smoothstep (lagodny start i koniec)
        float tt = show3D ? tiltTarget(t) : 0f;
        tiltRaw += (tt - tiltRaw) * (1 - (float) Math.pow(0.94, dt * 30));
        tilt = tiltRaw * tiltRaw * (3 - 2 * tiltRaw);
        Camera c = camera(t, route, dt);

        GLES20.glUseProgram(prog);
        GLES20.glUniform2f(uF, c.fx, c.fy);
        GLES20.glUniform1f(uSc, c.pxPerM());
        GLES20.glUniform1f(uTilt, c.tilt);
        GLES20.glUniform1f(uCamD, Camera.CAMD);
        GLES20.glUniform1f(uSq, Camera.SQUASH);
        GLES20.glUniform2f(uC, c.cx, c.cy);
        GLES20.glUniform2f(uScr, W, H);
        GLES20.glEnableVertexAttribArray(aPos);
        GLES20.glEnableVertexAttribArray(aExt);

        try {
            boolean ets2 = map != null && "ets2".equals(State.world);
            if (ets2) drawTiles(c);
            offMap = ets2 && !map.exists((int) Math.floor(t.x / map.tileSize), (int) Math.floor(t.y / map.tileSize));
            drawSim(c, roads);
            drawRoute(c, route, t.routeIdx);
        } catch (Exception ex) {
            StackTraceElement[] st = ex.getStackTrace();
            error = ex.getClass().getSimpleName() + ": " + ex.getMessage() + " | " + (st.length > 0 ? st[0].toString() : "");
        }

        cam = c;
        long end = System.nanoTime();
        frameMs = (int) ((end - now) / 1000000);
        frames++;
        if (fpsStart == 0) fpsStart = end;
        if (end - fpsStart >= 1000000000L) { fps = (int) (frames * 1e9 / (end - fpsStart)); frames = 0; fpsStart = end; }
    }

    // ---------------- podglad calej trasy po jej wyznaczeniu ----------------
    static volatile float overview;                 // 0..1 (dla paneli)
    private int routeGenSeen = -1;
    private float[] lastRouteArr;
    private long routeArrAt, ovStart = -1;
    private boolean ovArmed;
    private float ov, ovScale = 0.05f, ovX, ovY;
    private static final long OV_HOLD = 6000;

    private Camera camera(Telemetry t, float[] route, float dt) {
        long now = System.currentTimeMillis();
        if (route != lastRouteArr) { lastRouteArr = route; routeArrAt = now; }
        int gen = State.routeGen;
        if (gen != routeGenSeen) { ovArmed = true; routeGenSeen = gen; }
        // trasa przychodzi kawalkami (R0, R+...): podglad, gdy przestanie rosnac
        if (ovArmed && route.length >= 4 && now - routeArrAt > 400) { ovArmed = false; ovStart = now; skipOverview = false; }
        if (skipOverview) { ovStart = -1; skipOverview = false; }
        boolean on = ovStart >= 0 && now - ovStart < OV_HOLD && route.length >= 4;
        if (on) fitRoute(t, route);
        ov += ((on ? 1 : 0) - ov) * (1 - (float) Math.pow(on ? 0.93 : 0.95, dt * 30));
        if (ov < 0.002f) ov = 0;
        float e = ov * ov * (3 - 2 * ov);
        overview = e;
        if (e == 0) return new Camera(t, t.x, t.y, scale, tilt, W / 2f, H * 0.73f, W, H, 0);
        float sc = (float) Math.exp(Math.log(scale) + (Math.log(ovScale) - Math.log(scale)) * e);
        float cx = t.x + (ovX - t.x) * e, cy = t.y + (ovY - t.y) * e;
        float scy = H * 0.73f + (OV_CY - H * 0.73f) * e;
        return new Camera(t, cx, cy, sc, tilt * (1 - e), W / 2f, scy, W, H, e);
    }

    private static final float OV_TOP = 104, OV_BOTTOM = H - 118, OV_CY = (OV_TOP + OV_BOTTOM) / 2;

    /** skala i srodek, przy ktorych cala trasa (i ciezarowka) miesci sie w widoku z gory, w ukladzie "kurs w gore" */
    private void fitRoute(Telemetry t, float[] route) {
        double h = Math.toRadians(t.heading);
        float fx = (float) Math.sin(h), fy = (float) Math.cos(h);
        float rMin = 0, rMax = 0, fMin = 0, fMax = 0;
        int n = route.length / 2, step = Math.max(1, n / 2000);
        for (int i = 0; i < n; i += step) {
            float dx = route[2 * i] - t.x, dy = route[2 * i + 1] - t.y;
            float r = dx * fy - dy * fx, f = dx * fx + dy * fy;
            rMin = Math.min(rMin, r); rMax = Math.max(rMax, r); fMin = Math.min(fMin, f); fMax = Math.max(fMax, f);
        }
        float dx = route[2 * n - 2] - t.x, dy = route[2 * n - 1] - t.y;
        float r = dx * fy - dy * fx, f = dx * fx + dy * fy;
        rMin = Math.min(rMin, r); rMax = Math.max(rMax, r); fMin = Math.min(fMin, f); fMax = Math.max(fMax, f);
        float aw = W - 2 * 60, ah = OV_BOTTOM - OV_TOP - 60;
        float s = Math.min(aw / Math.max(50, rMax - rMin), ah / Math.max(50, fMax - fMin)) / Camera.Z;
        ovScale = Math.max(0.0004f, Math.min(1.6f, s));
        float rc = (rMin + rMax) / 2, fc = (fMin + fMax) / 2;
        ovX = t.x + rc * fy + fc * fx;
        ovY = t.y - rc * fx + fc * fy;
    }

    // ---------------- wygladzanie, zoom, pochylenie (jak w WinCE) ----------------
    private float dispX, dispY, dispH;
    private boolean haveDisp;
    private long lastSmooth;

    private void smooth(Telemetry t) {
        int now = State.now();
        float age = Math.min(now - t.stamp, 300) / 1000f;
        float v = t.speed / 3.6f * (t.gear < 0 ? -1 : 1);
        double hr = Math.toRadians(t.heading);
        float px = t.x + (float) Math.sin(hr) * v * age, py = t.y + (float) Math.cos(hr) * v * age;
        float dt = Math.min(now - lastSmooth, 200) / 1000f;
        lastSmooth = now;
        float dx = px - dispX, dy = py - dispY;
        if (!haveDisp || dx * dx + dy * dy > 60 * 60) {
            dispX = px; dispY = py; dispH = t.heading; haveDisp = true;
        } else {
            float kk = 1f - (float) Math.exp(-dt / 0.08f);
            dispX += dx * kk; dispY += dy * kk;
            float dh = t.heading - dispH;
            while (dh > 180) dh -= 360;
            while (dh < -180) dh += 360;
            dispH += dh * (1f - (float) Math.exp(-dt / 0.12f));
            if (dispH < 0) dispH += 360; else if (dispH >= 360) dispH -= 360;
        }
        t.x = dispX; t.y = dispY; t.heading = dispH;
    }

    static boolean isTurn(String nt, boolean withFinish) {
        return nt.equals("L") || nt.equals("R") || nt.equals("SL") || nt.equals("SR") || nt.equals("KL") || nt.equals("KR")
                || nt.equals("U") || nt.startsWith("O") || (withFinish && nt.equals("F"));
    }

    private static float tiltTarget(Telemetry t) {
        return isTurn(t.nextType, false) && t.nextDist > 0 && t.nextDist < 300 ? 0f : 1f;
    }

    private static final float ZoomStop = 2.6f, ZoomFast = 0.22f, ZoomFastKmh = 100f, ZoomManeuver = 1.6f, ManeuverZoomDist = 450f;

    private float zoomTarget(Telemetry t) {
        float kk = (float) Math.pow(Math.min(1f, Math.abs(t.speed) / ZoomFastKmh), 1.3);
        float z = (float) Math.exp(Math.log(ZoomStop) + (Math.log(ZoomFast) - Math.log(ZoomStop)) * kk);
        if (isTurn(t.nextType, true) && t.nextDist > 0 && t.nextDist < ManeuverZoomDist) {
            float avail = (H * 0.73f - (M + 140) - 20) * 0.85f / Camera.Z;
            z = Math.max(ZoomFast, Math.min(ZoomManeuver, avail / Math.max(t.nextDist, 25f)));
        }
        return z;
    }

    // ---------------- geometria: pasy drog, zaokraglone konce, wielokaty ----------------
    static final class FB {
        float[] a = new float[8192];
        int n;
        void v(float x, float y, float ex, float ey) {
            if (n + 4 > a.length) { float[] b = new float[a.length * 2]; System.arraycopy(a, 0, b, 0, n); a = b; }
            a[n++] = x; a[n++] = y; a[n++] = ex; a[n++] = ey;
        }
        int verts() { return n / 4; }
    }

    private static final int CAP = 8;
    private static final float[] CAPC = new float[CAP + 1], CAPS = new float[CAP + 1];
    static { for (int i = 0; i <= CAP; i++) { CAPC[i] = (float) Math.cos(2 * Math.PI * i / CAP); CAPS[i] = (float) Math.sin(2 * Math.PI * i / CAP); } }

    private static void cap(FB fb, float x, float y) {
        for (int i = 0; i < CAP; i++) {
            fb.v(x, y, 0, 0);
            fb.v(x, y, CAPC[i], CAPS[i]);
            fb.v(x, y, CAPC[i + 1], CAPS[i + 1]);
        }
    }

    /** pas wzdluz polilinii: kazdy odcinek = 6 wierzcholkow (laczenia "miter" z ograniczeniem), opcjonalnie okragle konce */
    static void stroke(FB fb, float[] xy, int off, int n, boolean caps) {
        if (n < 2) return;
        float pnx = 0, pny = 0;
        for (int i = 0; i < n - 1; i++) {
            float ax = xy[off + 2 * i], ay = xy[off + 2 * i + 1], bx = xy[off + 2 * i + 2], by = xy[off + 2 * i + 3];
            float dx = bx - ax, dy = by - ay, len = (float) Math.sqrt(dx * dx + dy * dy);
            float nx, ny;
            if (len < 1e-4f) { nx = pnx; ny = pny; if (nx == 0 && ny == 0) ny = 1; }
            else { nx = -dy / len; ny = dx / len; }
            // rozszerzenie na poczatku odcinka (miter z poprzednim)
            float sx = nx, sy = ny;
            if (i > 0) { float[] m = miter(pnx, pny, nx, ny); sx = m[0]; sy = m[1]; }
            // na koncu (miter z nastepnym)
            float ex = nx, ey = ny;
            if (i < n - 2) {
                float cx = xy[off + 2 * i + 4], cy = xy[off + 2 * i + 5];
                float qx = cx - bx, qy = cy - by, ql = (float) Math.sqrt(qx * qx + qy * qy);
                if (ql > 1e-4f) { float[] m = miter(nx, ny, -qy / ql, qx / ql); ex = m[0]; ey = m[1]; }
            }
            fb.v(ax, ay, sx, sy); fb.v(ax, ay, -sx, -sy); fb.v(bx, by, ex, ey);
            fb.v(bx, by, ex, ey); fb.v(ax, ay, -sx, -sy); fb.v(bx, by, -ex, -ey);
            pnx = nx; pny = ny;
        }
        if (caps) { cap(fb, xy[off], xy[off + 1]); cap(fb, xy[off + 2 * n - 2], xy[off + 2 * n - 1]); }
    }

    private static final float[] mt = new float[2];

    private static float[] miter(float n1x, float n1y, float n2x, float n2y) {
        float mx = n1x + n2x, my = n1y + n2y, ml = (float) Math.sqrt(mx * mx + my * my);
        if (ml < 1e-3f) { mt[0] = n2x; mt[1] = n2y; return mt; }
        mx /= ml; my /= ml;
        float k = mx * n2x + my * n2y;
        float s = 1f / Math.max(k, 0.5f);           // ostre katy: miter najwyzej 2x
        mt[0] = mx * s; mt[1] = my * s;
        return mt;
    }

    /** wielokat -> trojkaty (ear clipping, w razie porazki wachlarz) */
    static void fill(FB fb, float[] xy, int n) {
        if (n >= 2 && xy[0] == xy[2 * n - 2] && xy[1] == xy[2 * n - 1]) n--;
        if (n < 3) return;
        int[] idx = new int[n];
        float area = 0;
        for (int i = 0; i < n; i++) { idx[i] = i; int j = (i + 1) % n; area += xy[2 * i] * xy[2 * j + 1] - xy[2 * j] * xy[2 * i + 1]; }
        boolean ccw = area > 0;
        int count = n, guard = 0;
        int i = 0;
        while (count > 3 && guard < n * n) {
            guard++;
            int a = idx[(i + count - 1) % count], b = idx[i % count], c = idx[(i + 1) % count];
            float ax = xy[2 * a], ay = xy[2 * a + 1], bx = xy[2 * b], by = xy[2 * b + 1], cx = xy[2 * c], cy = xy[2 * c + 1];
            float cross = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
            boolean convex = ccw ? cross > 0 : cross < 0;
            boolean ear = convex;
            if (ear) for (int k = 0; k < count; k++) {
                int p = idx[k];
                if (p == a || p == b || p == c) continue;
                if (inTri(xy[2 * p], xy[2 * p + 1], ax, ay, bx, by, cx, cy)) { ear = false; break; }
            }
            if (ear) {
                fb.v(ax, ay, 0, 0); fb.v(bx, by, 0, 0); fb.v(cx, cy, 0, 0);
                int r = i % count;
                System.arraycopy(idx, r + 1, idx, r, count - r - 1);
                count--;
                if (i >= count) i = 0;
            } else i = (i + 1) % count;
        }
        if (count >= 3)
            for (int k = 1; k < count - 1; k++) {
                fb.v(xy[2 * idx[0]], xy[2 * idx[0] + 1], 0, 0);
                fb.v(xy[2 * idx[k]], xy[2 * idx[k] + 1], 0, 0);
                fb.v(xy[2 * idx[k + 1]], xy[2 * idx[k + 1] + 1], 0, 0);
            }
    }

    private static boolean inTri(float px, float py, float ax, float ay, float bx, float by, float cx, float cy) {
        float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        boolean neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    private static int upload(FB fb) {
        int[] b = new int[1];
        GLES20.glGenBuffers(1, b, 0);
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, b[0]);
        FloatBuffer f = ByteBuffer.allocateDirect(fb.n * 4).order(ByteOrder.nativeOrder()).asFloatBuffer();
        f.put(fb.a, 0, fb.n).position(0);
        GLES20.glBufferData(GLES20.GL_ARRAY_BUFFER, fb.n * 4, f, GLES20.GL_STATIC_DRAW);
        return b[0];
    }

    private static void free(int vbo) { if (vbo != 0) GLES20.glDeleteBuffers(1, new int[] { vbo }, 0); }

    private void bind(int vbo) {
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, vbo);
        GLES20.glVertexAttribPointer(aPos, 2, GLES20.GL_FLOAT, false, 16, 0);
        GLES20.glVertexAttribPointer(aExt, 2, GLES20.GL_FLOAT, false, 16, 8);
    }

    private void color(float[] c) { GLES20.glUniform4f(uColor, c[0], c[1], c[2], c[3]); }

    // ---------------- kafelki ----------------
    private static final class TileGeo {
        int vbo, used;
        final int[] sS = new int[8], sN = new int[8], fS = new int[8], fN = new int[8], hS = new int[8], hN = new int[8];
    }

    private final Map<Integer, TileGeo> geo = new HashMap<>();
    private int frameNo;
    private static final int MAX_GEO = 128;

    private static TileGeo build(Tile tile, FB fb) {
        TileGeo g = new TileGeo();
        fb.n = 0;
        float[] xy = new float[256];
        for (int cls = 1; cls <= 7; cls++) {
            for (int kind = 0; kind < 3; kind++) {           // 0 linie, 1 wypelnienia, 2 dziury
                int start = fb.verts();
                for (TileLine l : tile.lines) {
                    if (l.cls != cls || l.flags != kind) continue;
                    int n = l.xy.length / 2;
                    if (xy.length < 2 * n) xy = new float[2 * n];
                    for (int i = 0; i < 2 * n; i++) xy[i] = l.xy[i];
                    if (kind == 0) stroke(fb, xy, 0, n, cls <= 4);
                    else fill(fb, xy, n);
                }
                int cnt = fb.verts() - start;
                if (kind == 0) { g.sS[cls] = start; g.sN[cls] = cnt; }
                else if (kind == 1) { g.fS[cls] = start; g.fN[cls] = cnt; }
                else { g.hS[cls] = start; g.hN[cls] = cnt; }
            }
        }
        g.vbo = fb.n > 0 ? upload(fb) : 0;
        return g;
    }

    private final FB tileFb = new FB();

    private float roadHalf(int cls, Camera c) {
        float px = ROAD_M[cls] == 0 ? ROAD_FIX_PX[cls] : Math.max(ROAD_MIN_PX[cls], Math.min(40, ROAD_M[cls] * c.pxPerM()));
        return px / 2 / c.pxPerM();
    }

    private void drawTiles(Camera c) {
        frameNo++;
        int T = map.tileSize;
        float view = (W * 0.62f + 520 * c.tilt) / c.pxPerM();
        int tx0 = (int) Math.floor((c.x - view) / T) - 1, tx1 = (int) Math.floor((c.x + view) / T) + 1;
        int ty0 = (int) Math.floor((c.y - view) / T) - 1, ty1 = (int) Math.floor((c.y + view) / T) + 1;
        if ((long) (tx1 - tx0 + 1) * (ty1 - ty0 + 1) > 100) return;      // podglad dlugiej trasy: sama trasa
        List<int[]> vis = new ArrayList<>();
        List<TileGeo> gs = new ArrayList<>();
        int built = 0;
        for (int tx = tx0; tx <= tx1; tx++)
            for (int ty = ty0; ty <= ty1; ty++) {
                int key = (tx << 16) ^ (ty & 0xffff);
                TileGeo g = geo.get(key);
                if (g == null) {
                    Tile tile = map.get(tx, ty);
                    if (tile == null || built >= 3) continue;     // najwyzej 3 nowe kafelki na klatke (bez szarpniec)
                    g = build(tile, tileFb);
                    geo.put(key, g);
                    built++;
                }
                g.used = frameNo;
                if (g.vbo != 0) { gs.add(g); vis.add(new int[] { tx, ty }); }
            }
        if (geo.size() > MAX_GEO) {
            Iterator<Map.Entry<Integer, TileGeo>> it = geo.entrySet().iterator();
            while (it.hasNext() && geo.size() > MAX_GEO * 3 / 4) {
                TileGeo g = it.next().getValue();
                if (frameNo - g.used > 30) { free(g.vbo); it.remove(); }
            }
        }

        for (byte cls : DRAW_ORDER) {
            if (cls == 7 && c.scale < 0.3f) continue;
            if (cls >= 3 && c.pxPerM() < 0.12f) continue;               // z daleka tylko autostrady i drogi szybkie
            float half = roadHalf(cls, c);
            boolean casing = cls >= 1 && cls <= 4;
            if (casing) {
                float caseHalf = half + Math.max(1.5f, half * c.pxPerM() * 0.35f) / c.pxPerM();
                color(cls == 1 ? MOTOR_CASE : CASE);
                GLES20.glUniform1f(uHalf, caseHalf);
                for (int i = 0; i < gs.size(); i++) drawRange(gs.get(i), vis.get(i), c, T, gs.get(i).sS[cls], gs.get(i).sN[cls]);
            }
            if (FILL[cls] != null) {
                GLES20.glUniform1f(uHalf, 0);
                color(FILL[cls]);
                for (int i = 0; i < gs.size(); i++) drawRange(gs.get(i), vis.get(i), c, T, gs.get(i).fS[cls], gs.get(i).fN[cls]);
                color(BG);
                for (int i = 0; i < gs.size(); i++) drawRange(gs.get(i), vis.get(i), c, T, gs.get(i).hS[cls], gs.get(i).hN[cls]);
            }
            color(CLS[cls]);
            GLES20.glUniform1f(uHalf, half);
            for (int i = 0; i < gs.size(); i++) drawRange(gs.get(i), vis.get(i), c, T, gs.get(i).sS[cls], gs.get(i).sN[cls]);
        }
    }

    private void drawRange(TileGeo g, int[] txy, Camera c, int T, int start, int count) {
        if (count <= 0) return;
        bind(g.vbo);
        GLES20.glUniform2f(uOff, (float) ((double) txy[0] * T - c.x), (float) ((double) txy[1] * T - c.y));
        GLES20.glDrawArrays(GLES20.GL_TRIANGLES, start, count);
    }

    // ---------------- drogi symulatora (linie M|) ----------------
    private int simVbo, simVerts;
    private List<Road> simSrc;
    private float simOx, simOy;

    private void drawSim(Camera c, List<Road> roads) {
        if (roads.isEmpty()) return;
        if (roads != simSrc) {
            free(simVbo);
            FB fb = new FB();
            simOx = roads.get(0).xy[0]; simOy = roads.get(0).xy[1];
            for (Road r : roads) {
                float[] xy = new float[r.xy.length];
                for (int i = 0; i < xy.length; i += 2) { xy[i] = r.xy[i] - simOx; xy[i + 1] = r.xy[i + 1] - simOy; }
                stroke(fb, xy, 0, xy.length / 2, true);
            }
            simVbo = upload(fb); simVerts = fb.verts(); simSrc = roads;
        }
        bind(simVbo);
        GLES20.glUniform2f(uOff, simOx - c.x, simOy - c.y);
        float half = Math.max(4, 7 * c.pxPerM()) / 2 / c.pxPerM();
        color(CASE);
        GLES20.glUniform1f(uHalf, half + 2 / c.pxPerM());
        GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, simVerts);
        color(CLS[3]);
        GLES20.glUniform1f(uHalf, half);
        GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, simVerts);
    }

    // ---------------- trasa ----------------
    private int routeVbo, routeSegs;
    private float[] routeSrc;
    private float routeOx, routeOy;
    private final FB leadFb = new FB();
    private FloatBuffer leadBuf;

    private void drawRoute(Camera c, float[] route, int routeIdx) {
        int rn = route.length / 2;
        if (rn < 2) return;
        if (route != routeSrc) {
            free(routeVbo);
            routeOx = route[0]; routeOy = route[1];
            float[] xy = new float[route.length];
            for (int i = 0; i < xy.length; i += 2) { xy[i] = route[i] - routeOx; xy[i + 1] = route[i + 1] - routeOy; }
            FB fb = new FB();
            fb.a = new float[Math.max(8192, (rn - 1) * 24 + 16)];
            stroke(fb, xy, 0, rn, false);          // odcinek i = wierzcholki 6i..6i+5
            routeVbo = upload(fb); routeSegs = rn - 1; routeSrc = route;
        }
        int startPt = Math.max(0, Math.min(routeIdx + 1, rn - 1));
        float rwPx = Math.max(10, Math.min(30, 8 * c.pxPerM()));
        float half = rwPx / 2 / c.pxPerM();

        // lacznik ciezarowka -> trasa (gdy ciezarowka jest na trasie)
        float gx = route[2 * startPt] - c.t.x, gy = route[2 * startPt + 1] - c.t.y;
        boolean lead = Math.abs(gx) + Math.abs(gy) < 35;
        if (lead) {
            leadFb.n = 0;
            stroke(leadFb, new float[] { 0, 0, gx, gy }, 0, 2, true);
            if (leadBuf == null || leadBuf.capacity() < leadFb.n)
                leadBuf = ByteBuffer.allocateDirect(leadFb.n * 4 * 2).order(ByteOrder.nativeOrder()).asFloatBuffer();
            leadBuf.clear(); leadBuf.put(leadFb.a, 0, leadFb.n);
        }
        int first = startPt * 6, count = (routeSegs - startPt) * 6;
        float[][] passes = { ROUTE_CASE, ROUTE, ROUTE_HI };
        float[] halves = { half + 3 / c.pxPerM(), half, half * 0.3f };
        if (ROUTE_HI[3] < 1) { GLES20.glEnable(GLES20.GL_BLEND); GLES20.glBlendFunc(GLES20.GL_SRC_ALPHA, GLES20.GL_ONE_MINUS_SRC_ALPHA); }
        for (int p = 0; p < 3; p++) {
            color(passes[p]);
            GLES20.glUniform1f(uHalf, halves[p]);
            if (count > 0) {
                bind(routeVbo);
                GLES20.glUniform2f(uOff, routeOx - c.x, routeOy - c.y);
                GLES20.glDrawArrays(GLES20.GL_TRIANGLES, first, count);
            }
            if (lead && p < 2) {
                GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, 0);
                leadBuf.position(0);
                GLES20.glVertexAttribPointer(aPos, 2, GLES20.GL_FLOAT, false, 16, leadBuf);
                leadBuf.position(2);
                GLES20.glVertexAttribPointer(aExt, 2, GLES20.GL_FLOAT, false, 16, leadBuf);
                GLES20.glUniform2f(uOff, c.t.x - c.x, c.t.y - c.y);
                GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, leadFb.verts());
            }
        }
        GLES20.glDisable(GLES20.GL_BLEND);
    }
}
