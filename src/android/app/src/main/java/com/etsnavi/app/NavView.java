package com.etsnavi.app;

import android.annotation.SuppressLint;
import android.graphics.Canvas;
import android.view.MotionEvent;
import android.view.View;

import com.etsnavi.app.G.Box;
import com.etsnavi.app.G.Font;
import com.etsnavi.app.MapStore.Tile;
import com.etsnavi.app.MapStore.TileLabel;
import com.etsnavi.app.Model.*;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.Locale;

import static com.etsnavi.app.G.argb;
import static com.etsnavi.app.G.rgb;
import static com.etsnavi.app.G.WHITE;
import static com.etsnavi.app.Icons.*;

// Warstwa paneli nad mapa GL (MapGL): panele jazdy, napisy i POI na mapie, ciezarowka, menu.
// Zwykly View z akceleracja sprzetowa Androida. Logika jak w src/device/etsnavi (MainForm, Ui, InfoBar),
// wyglad zaprojektowany od nowa pod tablet. Uklad logiczny: wysokosc 600, szerokosc wg proporcji ekranu.
@SuppressLint("ViewConstructor")
final class NavView extends View {
    int W = 1024;
    static final int H = 600;
    private static final float M = 14;
    private float k = 1;

    private final MainActivity act;
    private final NetClient net;
    private final MapStore map;
    private final G g = new G();

    // czcionki
    private final Font fDist = Font.bold(50), fNext = Font.condBold(26), fNextSmall = Font.cond(22);
    private final Font fSpeed = Font.bold(56), fUnit = Font.cond(18), fGear = Font.bold(56), fSmall = Font.cond(18);
    private final Font fEtaVal = Font.bold(28), fEtaLbl = Font.cond(16), fStreet = Font.condBold(21), fClock = Font.condBold(24);
    private final Font fCity = Font.bold(22), fCityBig = Font.bold(26), fPoiLbl = Font.condBold(16), fBanner = Font.condBold(22);
    private final Font fTitle = Font.bold(30), fCardT = Font.bold(26), fCardS = Font.cond(19), fBtnT = Font.condBold(23), fBtnS = Font.cond(17);
    private final Font fRow = Font.bold(25), fBig = Font.bold(40), fStatus = Font.regular(22), fHint = Font.cond(18);

    private final int cMap = rgb(20, 26, 39), cFar = rgb(10, 14, 23);
    private int frames, lastFpsTick = State.now(), fps, drawMs;

    NavView(MainActivity act, NetClient net, MapStore map) {
        super(act);
        this.act = act;
        this.net = net;
        this.map = map;
        MapGL.show3D = act.prefs().getBoolean("show3d", true);
        setFocusable(true);
    }

    @Override
    protected void onSizeChanged(int w, int h, int ow, int oh) {
        k = h / (float) H;
        W = Math.round(w / k);
    }

    private int lastFrame;
    private float frameDt = 0.016f;

    @Override
    protected void onDraw(Canvas c) {
        int now = State.now();
        frameDt = lastFrame == 0 ? 0.016f : Math.min(100, now - lastFrame) / 1000f;
        lastFrame = now;
        if (State.quitRequested) { act.finish(); return; }
        net.watchdog();
        c.save();
        c.scale(k, k);
        g.c = c;
        paint();
        c.restore();
        postInvalidateOnAnimation();
    }

    // ---------------- dotyk: stuk, przeciaganie list, Wstecz ----------------

    @Override
    public boolean onTouchEvent(MotionEvent e) {
        int a = e.getActionMasked();
        float x = e.getX() / k, y = e.getY() / k;
        int t = State.now();
        if (a == MotionEvent.ACTION_DOWN) down(x, y, t);
        else if (a == MotionEvent.ACTION_MOVE) move(y, t);
        else if (a == MotionEvent.ACTION_UP) up(x, y);
        else if (a == MotionEvent.ACTION_CANCEL) { touching = false; dragging = false; }
        return true;
    }

    void back() { onBack(); }

    private float downX, downY, lastY, lastT, vel;
    private boolean dragging, touching, pressedUi, pressedMap;

    private void down(float x, float y, int t) {
        downX = x; downY = y; lastY = y; lastT = t; vel = 0; dragging = false; touching = true;
        pressedMap = screen == Screen.Map;
        pressedUi = !pressedMap;
    }

    private void move(float y, int t) {
        if (!touching) return;
        if (!dragging && Math.abs(y - downY) > 14 && scrollMax > 0) { dragging = true; pressedUi = false; }
        if (dragging) {
            float dt = Math.max(1, t - lastT);
            scrollY = clampScroll(scrollY - (y - lastY));
            vel = 0.7f * vel + 0.3f * (-(y - lastY) / dt);
            lastY = y; lastT = t;
        }
    }

    private void up(float x, float y) {
        if (!touching) return;
        touching = false;
        if (dragging) { dragging = false; return; }
        if (Math.abs(x - downX) > 30 || Math.abs(y - downY) > 30) { pressedUi = false; return; }
        if (pressedMap) tapMap(x, y);
        else {
            Btn b = hit(x, y);
            if (pressedUi && b != null && b.r.contains(downX, downY)) b.tap.run();
        }
        pressedUi = false;
    }

    private void onBack() {
        if (screen == Screen.Map) {
            if (MapGL.overview > 0.05f) { MapGL.skipOverview = true; return; }
            act.confirmExit();
        }
        else if (backTo != null) backTo.run();
        else go(Screen.Map);
    }

    private void tapMap(float x, float y) {
        if (closeBtn.contains(x, y)) act.confirmExit();
        else if (menuBtn.contains(x, y) || etaBox.contains(x, y)) go(Screen.Menu);
        else if (enterRect.contains(x, y)) net.send("C|activate");
        else if (MapGL.overview > 0.05f) MapGL.skipOverview = true;
    }

    // blad jednej klatki nie moze wywalic programu: zglaszamy go do logu na PC (jak WinCE), najwyzej co 5 s
    private int lastErrTick = -10000;

    private void reportError(Exception ex) {
        int now = State.now();
        if (now - lastErrTick < 5000) return;
        lastErrTick = now;
        StackTraceElement[] st = ex.getStackTrace();
        net.send("E|" + ex.getClass().getSimpleName() + ": " + ex.getMessage() + " | " + (st.length > 0 ? st[0].toString() : ""));
    }

    // ---------------- klatka ----------------

    private void paint() {
        int t0 = State.now();
        boolean conn = State.connected;
        Camera cam = MapGL.cam;
        try {
        if (screen != Screen.Map) drawUi();
        else if (cam == null || State.tele == null) drawWaiting(conn);
        else {
            Telemetry t = cam.t;
            drawOverlay(cam);
            if (cam.overview > 0.5f) drawOverviewCard(t);
            else { drawManeuverCard(t); drawLanes(t); drawAlerts(); }
            drawTopRight(t);
            drawSpeed(t);
            drawEta(t);
            drawGear(t);
            drawEnterButton(t);
            if (MapGL.offMap) g.textMid(Lang.T("map.offmap"), fCardT, TEXT_DIM, W / 2f, H * 0.45f);
            if (!conn || State.now() - t.stamp > 3000) drawLost(conn);
        }
        } catch (Exception ex) {
            reportError(ex);
        }
        String glErr = MapGL.error;
        if (glErr != null) { MapGL.error = null; net.send("E|GL " + glErr); }
        if (showFps) {
            String s = "mapa " + MapGL.fps + " fps " + MapGL.frameMs + " ms" + (MapGL.msaa ? " MSAA 4x" : "") + "   panele " + fps + " fps " + drawMs + " ms";
            g.round(argb(170, 0, 0, 0), M, H / 2f - 18, g.textW(s, fSmall) + 16, 30, 8);
            g.text(s, fSmall, GREEN, M + 8, H / 2f - 14);
        }
        drawMs = State.now() - t0;
        frames++;
        int now = State.now();
        if (now - lastFpsTick >= 2000) {
            fps = frames * 1000 / (now - lastFpsTick);
            frames = 0; lastFpsTick = now;
            net.send("S|" + MapGL.fps + "|" + MapGL.frameMs + "|" + (State.tele == null ? "brak danych" : "ok") + "|android GL"
                    + (MapGL.msaa ? " MSAA" : "") + ", panele " + fps + " fps " + drawMs + " ms");
        }
    }

    /** czcionka zmniejszana (najwyzej do minPx), az tekst sie zmiesci: tekst caly, jak na WinCE, wielokropek dopiero na koncu */
    private Font shrink(String s, Font f, float maxW, float minPx) {
        if (s == null || g.textW(s, f) <= maxW) return f;
        float p = Math.max(minPx, f.px * maxW / g.textW(s, f));
        Font ff = f.size(p);
        while (ff.px > minPx && g.textW(s, ff) > maxW) ff = f.size(ff.px - 1);
        return ff;
    }

    private void fitDraw(String s, Font f, float minPx, int color, float x, float y, float maxW) {
        Font ff = shrink(s, f, maxW, minPx);
        g.text(fitText(s, ff, maxW), ff, color, x, y + (f.px - ff.px) * 0.55f);
    }

    private void fitMid(String s, Font f, float minPx, int color, float cx, float cy, float maxW) {
        Font ff = shrink(s, f, maxW, minPx);
        g.textMid(fitText(s, ff, maxW), ff, color, cx, cy);
    }

    private String fitText(String s, Font f, float maxW) {
        if (s == null) return "";
        if (g.textW(s, f) <= maxW) return s;
        for (int n = s.length() - 1; n > 0; n--) {
            String c = trimEnd(s.substring(0, n)) + "…";
            if (g.textW(c, f) <= maxW) return c;
        }
        return "";
    }

    private static String trimEnd(String s) {
        int e = s.length();
        while (e > 0 && ",- ".indexOf(s.charAt(e - 1)) >= 0) e--;
        return s.substring(0, e);
    }

    private void marquee(String s, Font f, int color, float x, float y, float w, float h) {
        if (s == null || s.length() == 0) return;
        float tw = g.textW(s, f);
        if (tw <= w) { g.text(s, f, color, x + (w - tw) / 2, y); return; }
        float travel = tw - w + 12, speed = 45f;
        int scrollMs = (int) (travel / speed * 1000), cycle = 2000 + scrollMs + 1500;
        int ph = (State.now() & Integer.MAX_VALUE) % cycle;
        float off = ph < 2000 ? 0 : ph < 2000 + scrollMs ? (ph - 2000) * speed / 1000f : travel;
        g.clip(x, y - 4, w, h);
        g.text(s, f, color, x - off, y);
        g.unclip();
    }

    // ---------------- ekran oczekiwania ----------------

    private void drawWaiting(boolean conn) {
        g.grad(new Box(0, 0, W, H), rgb(18, 28, 48), BG);
        float cx = W * 0.5f;
        Icons.logo(g, cx, 170, 74);
        g.textMid("ETSNavi", fBig, TEXT, cx, 300);
        String st = conn ? Lang.T("wait.connected") : State.status;
        Box card = new Box(cx - 330, 340, 660, 120);
        g.panel(CARD, card, 20);
        boolean blink = (State.now() / 600) % 2 == 0;
        g.circle(conn ? GREEN : blink ? AMBER : argb(80, 255, 190, 70), card.x + 30, card.y + 34, 8);
        g.textRect(st, fStatus, TEXT, card.x + 52, card.y + 18, card.w - 72, card.h - 26);
        String hint = Lang.T(conn ? "wait.hint_game" : net.isUsb() ? "and.hint_usb" : "and.hint_wifi");
        g.textMid(hint, fHint, TEXT_DIM, cx, 492);
        String miss = act.missingData();
        if (miss != null) g.textMid(miss, fHint, RED, cx, 524);
        drawMenuButton();
    }

    private void drawLost(boolean conn) {
        g.fillRect(argb(110, 0, 0, 0), 0, 0, W, H);
        String title = conn ? Lang.T("lost.nodata") : Lang.T("lost.title");
        String sub;
        if (conn) sub = Lang.T("lost.nodata.sub");
        else {
            String st = State.status == null ? "" : State.status;
            int nl = st.indexOf('\n');
            sub = nl >= 0 ? st.substring(nl + 1).trim() : Lang.T(net.isUsb() ? "and.lost.usb" : "and.lost.wifi");
        }
        Box r = new Box(W / 2f - 300, H / 2f - 70, 600, 128);
        g.panel(rgb(120, 28, 30), r, 22);
        if ((State.now() / 500) % 2 == 0) g.circle(WHITE, r.x + 34, r.y + 40, 9);
        g.text(title, fCardT, WHITE, r.x + 60, r.y + 22);
        g.textRect(sub, fCardS, argb(220, 255, 255, 255), r.x + 60, r.y + 62, r.w - 84, 60);
    }

    // ---------------- napisy, POI, meta i ciezarowka na mapie GL ----------------

    private void drawOverlay(Camera c) {
        // mgla przy horyzoncie w widoku pochylonym
        if (c.tilt > 0.05f) g.grad(new Box(0, 0, W, H * 0.42f), G.alpha(cFar, (int) (255 * Math.min(1, c.tilt))), G.alpha(cMap, 0));
        List<MapLabel> labels;
        float[] route;
        synchronized (State.SYNC) { labels = State.labels; route = State.route; }
        if (map != null && "ets2".equals(State.world)) drawTileLabels(c);
        for (MapLabel l : labels) {
            c.proj(l.x, l.y);
            if (c.sx < -100 || c.sx > W + 100 || c.sy < 0 || c.sy > H) continue;
            g.textHalo(l.text, fCity, TEXT, cMap, c.sx - g.textW(l.text, fCity) / 2, c.sy - g.textH(fCity) / 2);
        }
        int rn = route.length / 2;
        if (rn > 1) {
            c.proj(route[2 * rn - 2], route[2 * rn - 1]);
            if (c.sx > -50 && c.sx < W + 50 && c.sy > H * 0.12f && c.sy < H + 50) {
                g.circle(argb(90, 0, 0, 0), c.sx, c.sy + 2, 9);
                g.circle(WHITE, c.sx, c.sy, 8);
                Icons.flag(g, c.sx + 1, c.sy - 36, 6);
            }
        }
        c.proj(c.t.x, c.t.y);
        Icons.truck(g, c.sx, c.sy, 26 - 6 * c.overview);
    }

    private void drawTileLabels(Camera c) {
        int T = map.tileSize;
        float view = (W * 0.62f + 520 * c.tilt) / c.pxPerM();
        int tx0 = (int) Math.floor((c.x - view) / T) - 1, tx1 = (int) Math.floor((c.x + view) / T) + 1;
        int ty0 = (int) Math.floor((c.y - view) / T) - 1, ty1 = (int) Math.floor((c.y + view) / T) + 1;
        if ((long) (tx1 - tx0 + 1) * (ty1 - ty0 + 1) > 100) return;
        boolean showPoi = c.scale > 0.4f && c.overview < 0.5f;
        for (int pass = 0; pass < 2; pass++)      // najpierw POI, na wierzchu miasta
            for (int tx = tx0; tx <= tx1; tx++)
                for (int ty = ty0; ty <= ty1; ty++) {
                    Tile tile = map.get(tx, ty);
                    if (tile == null) continue;
                    float ox = tile.tx * T, oy = tile.ty * T;
                    for (TileLabel lb : tile.labels) {
                        boolean city = lb.kind == 0;
                        if (city != (pass == 1)) continue;
                        if (!city && !showPoi) continue;
                        c.proj(ox + lb.x, oy + lb.y);
                        float sx = c.sx, sy = c.sy;
                        if (sx < -80 || sx > W + 80 || sy < H * 0.12f || sy > H) continue;
                        if (city) {
                            Font f = c.scale < 0.5f ? fCityBig : fCity;
                            g.textHalo(lb.text, f, TEXT, cFar, sx - g.textW(lb.text, f) / 2, sy - g.textH(f) / 2);
                        } else {
                            Icons.poi(g, lb.kind, sx, sy);
                            if (lb.kind == 1 && c.scale > 0.6f) g.textHalo(lb.text, fPoiLbl, rgb(205, 190, 235), cFar, sx + 17, sy - 10);
                        }
                    }
                }
    }

    // podglad calej trasy: zamiast karty manewru
    private void drawOverviewCard(Telemetry t) {
        Box b = new Box(W / 2f - 260, M, 520, 84);
        g.panel(PANEL, b, 22);
        Icons.flag(g, b.x + 28, b.y + 24, 6);
        String s = t.distRemain > 0 ? formatDist(t.distRemain) + "   \u00b7   " + formatTime(t.eta) : Lang.T("and.ov.title");
        fitDraw(s, fCardT, 18, TEXT, b.x + 72, b.y + 12, b.w - 90);
        g.text(Lang.T("and.ov.hint"), fCardS, TEXT_DIM, b.x + 72, b.y + 48);
    }

    // =====================================================================
    // panele jazdy
    // =====================================================================
    private final Box card = new Box(M, M, 460, 140);
    private Box menuBtn = Box.EMPTY, etaBox = Box.EMPTY, enterRect = Box.EMPTY;

    private void drawManeuverCard(Telemetry t) {
        if (t.nextType.length() == 0) { drawFreeCard(t); return; }
        float d = t.nextType.equals("F") && t.nextDist <= 0 ? t.distRemain : t.nextDist * t.scale;
        if (!t.nextType.equals("F") && d > 10000) { t.nextType = "S"; t.nextText = Lang.T("top.straight"); }
        boolean near = !t.nextType.equals("S") && d < 300;
        g.round(0x30000000, card.x, card.y + 3, card.w, card.h + 2, 22);
        g.gradRound(card, 22, near ? rgb(40, 150, 100) : rgb(36, 112, 228), near ? rgb(22, 104, 70) : rgb(22, 72, 170));
        g.round(argb(60, 0, 0, 0), card.x, card.y, 132, card.h, 22);
        g.fillRect(argb(60, 0, 0, 0), card.x + 110, card.y, 22, card.h);
        Icons.maneuver(g, t.nextType, card.x + 66, card.y + 70, 108, WHITE, argb(110, 255, 255, 255));
        // odleglosc: liczba duza, jednostka mniejsza
        String ds = formatDist(d);
        int sp = ds.lastIndexOf(' ');
        float tx = card.x + 150;
        if (sp > 0) {
            String num = ds.substring(0, sp), unit = ds.substring(sp + 1);
            g.textBase(num, fDist, WHITE, tx, card.y + 66);
            g.textBase(unit, fNext, argb(220, 255, 255, 255), tx + g.textW(num, fDist) + 8, card.y + 66);
        } else g.textBase(ds, fDist, WHITE, tx, card.y + 66);
        // pasek zblizania do manewru (ostatnie 300 m)
        if (near && !t.nextType.equals("F")) {
            float frac = Math.max(0, Math.min(1, d / 300f));
            g.round(argb(70, 0, 0, 0), tx, card.y + 78, card.right() - tx - 18, 7, 4);
            g.round(WHITE, tx, card.y + 78, (card.right() - tx - 18) * frac, 7, 4);
        }
        int[] col = { WHITE };
        String second = topSecondLine(t, col);
        fitDraw(second, fNext, 17, col[0], tx, card.y + 94, card.right() - tx - 14);
    }

    private void drawFreeCard(Telemetry t) {
        List<String[]> items = infoItems(t);
        g.panel(PANEL, card, 22);
        g.round(argb(40, 255, 255, 255), card.x, card.y, 132, card.h, 22);
        g.fillRect(argb(40, 255, 255, 255), card.x + 110, card.y, 22, card.h);
        Icons.maneuver(g, "S", card.x + 66, card.y + 70, 100, argb(200, 255, 255, 255), 0);
        float tx = card.x + 150, tw = card.right() - tx - 14;
        if (items.isEmpty()) { g.text(fitText(Lang.T("top.free"), fCardT, tw), fCardT, TEXT, tx, card.y + 52); return; }
        String[] it = items.get((State.now() & Integer.MAX_VALUE) / 4000 % items.size());
        g.textRect(it[0], fNext, colorOf(it[2]), tx, card.y + 26, tw, 64);
        if (it[1].length() > 0) fitDraw(it[1], fNextSmall, 16, TEXT_DIM, tx, card.y + 96, tw);
    }

    private void drawLanes(Telemetry t) {
        Lane[] lanes = t.lanes;
        if (lanes == null || lanes.length < 2 || t.nextDist <= 0 || t.nextDist > 400) return;
        float lw = 58, lh = 70;
        Box b = new Box(M, card.bottom() + 10, lanes.length * lw + 12, lh + 12);
        g.panel(PANEL, b, 16);
        for (int i = 0; i < lanes.length; i++) {
            Lane l = lanes[i];
            float x = b.x + 6 + i * lw;
            boolean on = l.active != Lane.NONE;
            if (on) g.round(argb(90, 64, 214, 140), x + 3, b.y + 6, lw - 6, lh, 10);
            if (i > 0) g.dashed(argb(90, 255, 255, 255), 2, new float[] { x, b.y + 12, x, b.y + lh }, 2);
            for (int br : l.branches)
                if (!on || br != l.active) Icons.lane(g, br, x + lw / 2, b.y + lh - 2, 52, argb(90, 255, 255, 255));
            if (on) Icons.lane(g, l.active, x + lw / 2, b.y + lh - 2, 52, WHITE);
        }
    }

    private Box closeBtn = Box.EMPTY;

    // prawy gorny rog jak na WinCE: zamknij (X), Menu, pod spodem zegar gry
    private void drawTopRight(Telemetry t) {
        drawMenuButton();
        if (t.gameMinutes < 0) return;
        String s = gameClock(t.gameMinutes);
        float w = g.textW(s, fClock) + 28;
        Box b = new Box(W - M - w, menuBtn.bottom() + 10, w, 46);
        g.panel(PANEL, b, 23);
        g.textMid(s, fClock, TEXT, b.cx(), b.cy());
    }

    private void drawMenuButton() {
        closeBtn = new Box(W - M - 64, M, 64, 64);
        g.panel(PANEL, closeBtn, 32);
        g.line(TEXT, 4, closeBtn.cx() - 12, closeBtn.cy() - 12, closeBtn.cx() + 12, closeBtn.cy() + 12);
        g.line(TEXT, 4, closeBtn.cx() - 12, closeBtn.cy() + 12, closeBtn.cx() + 12, closeBtn.cy() - 12);
        String mt = Lang.T("menu.button");
        float w = 52 + g.textW(mt, fBtnT) + 24;
        menuBtn = new Box(closeBtn.x - 10 - w, M, w, 64);
        g.panel(PANEL, menuBtn, 32);
        Icons.hamburger(g, menuBtn.x + 34, menuBtn.cy(), 30, TEXT);
        g.text(mt, fBtnT, TEXT, menuBtn.x + 58, menuBtn.cy() - g.textH(fBtnT) / 2);
    }

    private void drawSpeed(Telemetry t) {
        float r = 72, cx = M + r, cy = H - M - r;
        int kmh = Math.round(t.speed);
        boolean over = t.limit > 0 && kmh > t.limit + 2;
        g.circle(0x30000000, cx, cy + 3, r + 1);
        g.circle(PANEL, cx, cy, r);
        g.ring(over ? RED : PANEL_LINE, over ? 5 : 2, cx, cy, r - (over ? 2.5f : 1));
        g.textMid(Integer.toString(kmh), fSpeed, over ? RED : TEXT, cx, cy - 8);
        InfoData i = State.info;
        if (i != null && i.cruise && i.cruiseKmh > 0) {
            String s = Lang.F("unit.speed", i.cruiseKmh);
            float w = g.textW(s, fUnit) + 16;
            g.round(argb(200, 22, 90, 60), cx - w / 2, cy + 22, w, 26, 13);
            g.textMid(s, fUnit, GREEN, cx, cy + 35);
        } else g.textMid(Lang.T("unit.kmh"), fUnit, TEXT_DIM, cx, cy + 36);
        if (t.limit > 0) Icons.limit(g, t.limit, cx + r + 14, cy - r + 22, 38);
    }

    private void drawEta(Telemetry t) {
        boolean dest = t.distRemain > 0;
        String street = t.street == null ? "" : t.street;
        if (!dest && street.length() == 0) { etaBox = Box.EMPTY; return; }
        float w = Math.min(470, W - 2 * (M + 200)), h = dest ? 96 : 52;
        etaBox = new Box(W / 2f - w / 2, H - M - h, w, h);
        g.panel(PANEL, etaBox, 24);
        if (street.length() > 0) marquee(street, fStreet, TEXT_DIM, etaBox.x + 20, etaBox.y + 12, w - 40, 30);
        if (!dest) return;
        String arrive = t.gameMinutes >= 0 ? gameClock(t.gameMinutes + Math.round(t.eta / 60))
                : new SimpleDateFormat("HH:mm", Locale.US).format(new Date(System.currentTimeMillis() + (long) (t.eta * 1000)));
        String[] vals = { arrive, formatDist(t.distRemain), formatTime(t.eta) };
        String[] lbls = { Lang.T("and.eta.arrive"), Lang.T("and.eta.dist"), Lang.T("and.eta.time") };
        float colW = w / 3, vy = etaBox.y + (street.length() > 0 ? 44 : 22);
        for (int c = 0; c < 3; c++) {
            float ccx = etaBox.x + colW * c + colW / 2;
            g.textMid(vals[c], fEtaVal, c == 0 ? GREEN : TEXT, ccx, vy + 14);
            if (street.length() == 0) g.textMid(lbls[c], fEtaLbl, TEXT_DIM, ccx, vy + 44);
            if (c > 0) g.line(PANEL_LINE, 1.5f, etaBox.x + colW * c, vy - 2, etaBox.x + colW * c, vy + 32);
        }
    }

    private void drawGear(Telemetry t) {
        Box b = new Box(W - M - 150, H - M - 144, 150, 144);
        g.panel(PANEL, b, 22);
        String gs = t.gear == 0 ? "N" : t.gear < 0 ? "R" + (t.gear < -1 ? Integer.toString(-t.gear) : "") : Integer.toString(t.gear);
        g.textMid(gs, fGear, t.gear < 0 ? AMBER : TEXT, b.cx(), b.y + 46);
        // obroty: pasek z kolorowa strefa
        float bx = b.x + 16, bw = b.w - 32, by = b.y + 84;
        float rf = Math.min(1, t.rpm / 2500f);
        g.round(argb(60, 255, 255, 255), bx, by, bw, 8, 4);
        g.round(t.rpm > 2000 ? RED : t.rpm > 1600 ? AMBER : ACCENT, bx, by, Math.max(8, bw * rf), 8, 4);
        g.text(Lang.F("unit.rpm", t.rpm), fSmall, TEXT_DIM, bx, by + 10);
        // paliwo
        float frac = t.fuelCap > 0 ? Math.max(0, Math.min(1, t.fuel / t.fuelCap)) : 0;
        float fy = b.bottom() - 20;
        g.round(argb(60, 255, 255, 255), bx + 22, fy, bw - 22, 8, 4);
        g.round(frac < 0.15f ? RED : GREEN, bx + 22, fy, Math.max(8, (bw - 22) * frac), 8, 4);
        g.round(frac < 0.15f ? RED : TEXT_DIM, bx, fy - 6, 11, 16, 2);
        g.fillRect(PANEL, bx + 2.5f, fy - 3.5f, 6, 4);
    }

    private static String gameClock(long m) {
        String[] days = Lang.T("days").split(",");
        int d = (int) ((m / 1440) % 7);
        return (d < days.length ? days[d] : "") + " " + String.format(Locale.US, "%02d:%02d", (m / 60) % 24, m % 60);
    }

    private static String num1(float v) { return String.format(Locale.US, "%.1f", v).replace(".", Lang.T("num.dec")); }

    private static String formatDist(float m) {
        if (m < 1000) return Lang.F("unit.m", (int) (Math.round(m / 10) * 10));
        if (m < 10000) return Lang.F("unit.km", num1(m / 1000));
        return Lang.F("unit.km", Math.round(m / 1000));
    }

    private static String formatTime(float s) {
        int min = (int) Math.ceil(s / 60);
        if (min < 60) return Lang.F("unit.min", min);
        return Lang.F("unit.hmin", min / 60, String.format(Locale.US, "%02d", min % 60));
    }

    // ---------------- dane z gry: termin, odpoczynek, ostrzezenia, zdarzenia, Enter ----------------
    private int stoppedSince = -1;
    private String lastWarn = "";

    private static String dur(int min) {
        if (min < 60) return Lang.F("unit.min", min);
        if (min < 48 * 60) return Lang.F("unit.hmin", min / 60, min % 60);
        return Lang.F("unit.dh", min / 1440, (min % 1440) / 60);
    }

    private static String group(long v) {
        StringBuilder s = new StringBuilder(Long.toString(v));
        for (int i = s.length() - 3; i > (v < 0 ? 1 : 0); i -= 3) s.insert(i, ' ');
        return s.toString();
    }

    private static String money(long v) { return Lang.F("unit.eur", group(v)); }

    private List<String[]> infoItems(Telemetry t) {
        List<String[]> l = new ArrayList<>();
        InfoData i = State.info;
        if (i == null) return l;
        if (i.onJob && i.deliveryMin > 0) {
            int eta = t.eta > 0 ? (int) (t.eta / 60) : -1;
            String extra = "", col = "w";
            if (eta >= 0) {
                int margin = i.deliveryMin - eta;
                if (margin >= 0) { extra = Lang.F("info.on_time", dur(margin)); col = "g"; }
                else { extra = Lang.F("info.late", dur(-margin)); col = "r"; }
            }
            l.add(new String[] { Lang.F("info.deadline", dur(i.deliveryMin)), extra, col });
        }
        if (i.restMin >= 0)
            l.add(new String[] { Lang.F("info.rest", dur(i.restMin)), i.restMin < 60 ? Lang.T("info.rest_soon") : "", i.restMin < 60 ? "a" : "w" });
        if (i.onJob && i.cargo.length() > 0)
            l.add(new String[] { i.cargo + (i.cargoKg > 0 ? ", " + Lang.F("unit.t", num1(i.cargoKg / 1000f)) : ""),
                    i.income > 0 ? Lang.F("info.income", money(i.income)) : "", "w" });
        if (i.fuelRange > 0)
            l.add(new String[] { Lang.F("info.range", (int) i.fuelRange), i.fuelAvg > 0 ? Lang.F("info.avg", num1(i.fuelAvg * 100)) : "", "w" });
        return l;
    }

    private int colorOf(String c) { return c.equals("g") ? GREEN : c.equals("r") ? RED : c.equals("a") ? AMBER : WHITE; }

    private String topSecondLine(Telemetry t, int[] col) {
        col[0] = WHITE;
        if (t.nextType.equals("F") || t.nextDist * t.scale < 5000) return t.nextText;
        List<String[]> items = infoItems(t);
        if (items.isEmpty()) return t.nextText;
        int slot = (State.now() & Integer.MAX_VALUE) / 4000 % (items.size() + 1);
        if (slot == 0) return t.nextText;
        String[] it = items.get(slot - 1);
        col[0] = colorOf(it[2]);
        return it[1].length() > 0 ? it[0] + ", " + it[1] : it[0];
    }

    private void drawAlerts() {
        float x0 = card.right() + 14, x1 = menuBtn.x - 14;
        float y = M;
        if (x1 - x0 < 260) { x0 = card.right() + 14; x1 = W - M; y = M + 80; }
        InfoData i = State.info;
        String warn = i == null ? "" : i.warn;
        if (warn.length() > 0) {
            StringBuilder names = new StringBuilder();
            for (char c : warn.toCharArray()) { if (names.length() > 0) names.append(", "); names.append(Lang.T("warn." + c)); }
            if (warn.length() > lastWarn.length() || (!warn.equals(lastWarn) && warn.length() == lastWarn.length())) chime();
            Box r = new Box(x0, y, x1 - x0, 52);
            g.panel(argb(235, 170, 30, 30), r, 16);
            g.fillPoly(WHITE, new float[] { r.x + 30, r.y + 12, r.x + 44, r.y + 38, r.x + 16, r.y + 38 }, 3);
            g.textMid("!", fSmall, rgb(170, 30, 30), r.x + 30, r.y + 30);
            fitDraw(names.toString(), fBanner, 16, WHITE, r.x + 56, r.y + 12, r.w - 70);
            y += 62;
        }
        lastWarn = warn;

        GameEvent ev = null;
        synchronized (State.SYNC) {
            while (!State.events.isEmpty() && State.now() - State.events.get(0).tick > 8000) State.events.remove(0);
            if (!State.events.isEmpty()) ev = State.events.get(0);
        }
        if (ev == null) return;
        String text = eventText(ev);
        if (text.length() == 0) return;
        Box b = new Box(x0, y, x1 - x0, 52);
        g.panel(ev.kind.equals("fine") ? argb(235, 170, 30, 30) : argb(235, 30, 80, 170), b, 16);
        fitDraw(text, fBanner, 15, WHITE, b.x + 16, b.y + 12, b.w - 32);
    }

    private static long parseLong(String s) { try { return Long.parseLong(s); } catch (Exception e) { return 0; } }
    private static String P(GameEvent e, int i) { return e.p.length > i ? e.p[i] : ""; }

    private String eventText(GameEvent e) {
        switch (e.kind) {
            case "fine": return Lang.F("ev.fine", money(parseLong(P(e, 0))), Lang.T("off." + P(e, 1)));
            case "toll": return Lang.F("ev.toll", money(parseLong(P(e, 0))));
            case "ferry": return Lang.F("ev.ferry", P(e, 0), P(e, 1), money(parseLong(P(e, 2))));
            case "train": return Lang.F("ev.train", P(e, 0), P(e, 1), money(parseLong(P(e, 2))));
            case "refuel": return Lang.F("ev.refuel", P(e, 0));
        }
        return "";
    }

    private void chime() { if (!Speaker.muted) Speaker.say("ding"); }

    private void drawEnterButton(Telemetry t) {
        enterRect = Box.EMPTY;
        boolean can = State.keys.containsKey("activate") && State.enterHint;
        int now = State.now();
        if (!can || t.speed > 2) { stoppedSince = -1; return; }
        if (stoppedSince < 0) stoppedSince = now;
        if (now - stoppedSince < 1500) return;
        enterRect = new Box(W - M - 150, H - M - 144 - 12 - 64, 150, 64);
        g.panel(ACCENT, enterRect, 20);
        g.textMid(Lang.T("btn.enter"), fCardT, WHITE, enterRect.cx(), enterRect.cy());
    }

    // =====================================================================
    // menu
    // =====================================================================
    interface Painter { void paint(Box r, int color); }

    static final class Btn {
        Box r;
        String text, sub;
        boolean on, enabled = true, row, plain;
        Runnable tap;
        Painter icon;
    }

    enum Screen { Map, Menu, Vehicle, Info, Countries, Cities, Companies, Settings }

    private Screen screen = Screen.Map;
    private final List<Btn> btns = new ArrayList<>();
    private int animStart;
    private float scrollY, scrollMax;
    private Box viewport = Box.EMPTY;
    private String pickedCountry = "", pickedCity = "", pickedCityName = "";
    private boolean manualDest;
    private int flashTick; private String flashAction = "";
    private boolean showFps = false;
    private Runnable backTo;
    private static final float HeadH = 92;

    private boolean isPressed(Btn b) { return touching && pressedUi && !dragging && b.r.contains(downX, downY); }

    private Btn hit(float x, float y) {
        for (int i = btns.size() - 1; i >= 0; i--) {
            Btn b = btns.get(i);
            if (b.enabled && b.tap != null && b.r.contains(x, y) && (b.plain || viewport.w == 0 || viewport.contains(x, y))) return b;
        }
        return null;
    }

    private void go(Screen s) { screen = s; animStart = State.now(); scrollY = 0; vel = 0; act.setMapVisible(s == Screen.Map); }

    private float clampScroll(float s) { return Math.max(0, Math.min(scrollMax, s)); }

    private void cmd(String action) {
        net.send("C|" + action);
        flashAction = action; flashTick = State.now();
    }

    private Btn add(Box r, String text, String sub, boolean on, Runnable tap) {
        Btn b = new Btn(); b.r = r; b.text = text; b.sub = sub; b.on = on; b.tap = tap;
        btns.add(b);
        return b;
    }

    private void drawUi() {
        btns.clear();
        backTo = null;
        viewport = Box.EMPTY;
        scrollMax = 0;
        if (!touching && vel != 0) {               // bezwladnosc po przeciagnieciu
            scrollY = clampScroll(scrollY + vel * frameDt * 1000);
            vel *= (float) Math.pow(0.94, frameDt * 60);
            if (Math.abs(vel) < 0.02f) vel = 0;
        }
        g.grad(new Box(0, 0, W, H), rgb(19, 27, 44), BG);
        float p = Math.min(1f, (State.now() - animStart) / 220f);
        p = 1 - (1 - p) * (1 - p) * (1 - p);
        float slide = (1 - p) * 40;
        g.c.save();
        g.c.translate(0, slide);
        switch (screen) {
            case Menu: drawMenu(); break;
            case Vehicle: drawVehicle(); break;
            case Info: drawInfo(); break;
            case Countries: drawList(Lang.T("dest.country"), State.countries, this::pickCountry, null); break;
            case Cities: drawList(Lang.T("dest.city"), State.citiesOf.equals(pickedCountry) ? State.cities : null, this::pickCity, null); break;
            case Companies:
                drawList(Lang.F("dest.in", pickedCityName), State.companiesOf.equals(pickedCity) ? State.companies : null, this::pickCompany, Lang.T("dest.center"));
                break;
            case Settings: drawSettings(); break;
            default: break;
        }
        g.c.restore();
        if (slide > 0.5f) for (Btn b : btns) b.r = new Box(b.r.x, b.r.y + slide, b.r.w, b.r.h);
    }

    private void header(String title, String right, Runnable back) {
        backTo = back;
        Btn b = add(new Box(M, 14, 64, 64), "", null, false, back);
        b.plain = true;
        g.round(isPressed(b) ? CARD_PRESSED : CARD, b.r, 32);
        Icons.backArrow(g, b.r.cx(), b.r.cy(), 40, TEXT);
        g.text(title, fTitle, TEXT, M + 64 + 20, 25);
        if (right != null) g.text(right, fCardS, TEXT_DIM, W - M - g.textW(right, fCardS), 34);
    }

    private void drawCard(Btn b) {
        Box r = b.r;
        boolean pr = isPressed(b);
        if (pr) r = new Box(r.x + 3, r.y + 3, r.w - 6, r.h - 6);
        int bg = !b.enabled ? argb(150, 29, 38, 58) : pr ? CARD_PRESSED : b.on ? CARD_ON : CARD;
        g.round(0x28000000, r.x, r.y + 3, r.w, r.h, 20);
        g.round(bg, r, 20);
        if (b.on && b.enabled) g.roundStroke(argb(160, 64, 214, 140), 2, r, 20);
        int ink = b.enabled ? TEXT : TEXT_DIM;
        if (b.row) {
            Icons.flag(g, r.x + 24, r.cy() - 11, 5);
            fitDraw(b.text, fRow, 18, ink, r.x + 70, r.cy() - g.textH(fRow) / 2, r.w - 100);
            Icons.chevron(g, r.right() - 30, r.cy(), 36, TEXT_DIM, true);
            return;
        }
        if (b.icon != null) {
            float iy = r.y + r.h * 0.36f;
            b.icon.paint(new Box(r.cx() - 36, iy - 36, 72, 72), b.on ? GREEN : b.enabled ? ACCENT : TEXT_DIM);
            fitMid(b.text, fCardT, 18, ink, r.cx(), r.y + r.h * 0.70f, r.w - 20);
            if (b.sub != null) fitMid(b.sub, fCardS, 14, b.on ? GREEN : TEXT_DIM, r.cx(), r.y + r.h * 0.86f, r.w - 20);
            return;
        }
        float ty = b.sub != null ? r.cy() - 14 : r.cy();
        fitMid(b.text, fBtnT, 16, ink, r.cx(), ty, r.w - 16);
        if (b.sub != null) fitMid(b.sub, fBtnS, 13, b.on ? GREEN : TEXT_DIM, r.cx(), ty + 30, r.w - 16);
        if (b.on && b.enabled) g.circle(GREEN, r.right() - 18, r.y + 18, 6);
    }

    // ---------------- menu glowne ----------------

    private void drawMenu() {
        header(Lang.T("menu.title"), null, () -> go(Screen.Map));
        float gap = 16, cw = (W - 2 * M - 2 * gap) / 3, ch = (H - HeadH - M - gap) / 2;
        Telemetry tel = State.tele;
        String curDest = tel != null && tel.street.length() > 0 ? tel.street : null;
        String sub = curDest == null ? Lang.T("menu.dest.pick") : manualDest ? curDest : Lang.F("menu.dest.job", curDest);
        Object[][] items = {
                { Lang.T("menu.vehicle"), Lang.T("menu.vehicle.sub"), false, (Runnable) () -> go(Screen.Vehicle), (Painter) (r, c) -> Icons.menuTruck(g, r.cx(), r.cy(), r.w, c) },
                { Lang.T("menu.info"), Lang.T("menu.info.sub"), false, (Runnable) () -> go(Screen.Info), (Painter) (r, c) -> Icons.menuGauge(g, r.cx(), r.cy(), r.w, c) },
                { Lang.T("menu.dest"), sub, curDest != null, (Runnable) () -> { net.send("Q|countries"); go(Screen.Countries); }, (Painter) (r, c) -> Icons.menuFlag(g, r.cx(), r.cy(), r.w, c) },
                { Lang.T("menu.settings"), Lang.T("menu.settings.sub"), false, (Runnable) () -> go(Screen.Settings), (Painter) (r, c) -> Icons.menuGear(g, r.cx(), r.cy(), r.w, c) },
                { Lang.T("menu.voice"), Speaker.muted ? Lang.T("voice.off") : Lang.T("voice.on"), !Speaker.muted, (Runnable) this::toggleMute, (Painter) (r, c) -> Icons.menuSpeaker(g, r.cx(), r.cy(), r.w, c, Speaker.muted) },
                { Lang.T("menu.map"), Lang.T("menu.map.sub"), false, (Runnable) () -> go(Screen.Map), (Painter) (r, c) -> Icons.menuMap(g, r.cx(), r.cy(), r.w, c) },
        };
        for (int i = 0; i < items.length; i++) {
            Object[] it = items[i];
            Box r = new Box(M + (i % 3) * (cw + gap), HeadH + (i / 3) * (ch + gap), cw, ch);
            Btn b = add(r, (String) it[0], (String) it[1], (Boolean) it[2], (Runnable) it[3]);
            b.icon = (Painter) it[4];
            drawCard(b);
        }
    }

    private void toggleMute() {
        Speaker.muted = !Speaker.muted;
        act.prefs().edit().putBoolean("muted", Speaker.muted).apply();
    }

    // ---------------- pojazd: jedna przewijana siatka ----------------

    private void drawVehicle() {
        header(Lang.T("veh.title"), null, () -> go(Screen.Menu));
        Vehicle v = State.veh != null ? State.veh : new Vehicle();
        Object[][] items = {
                { Lang.T("veh.lights"), "light", v.low || v.parking, v.low ? Lang.T("veh.lights.low") : v.parking ? Lang.T("veh.lights.park") : null },
                { Lang.T("veh.high"), "hblight", v.high, null },
                { Lang.T("veh.beacon"), "beacon", v.beacon, null },
                { Lang.T("veh.hazard"), "flasher4way", v.hazard, null },
                { Lang.T("veh.wipers"), "wipers", v.wipers, null },
                { Lang.T("veh.cruise"), "cruiectrl", v.cruise, v.cruise ? Lang.F("unit.speed", v.cruiseKmh) : null },
                { Lang.T("veh.cruise.down"), "cruiectrldec", v.cruise, v.cruise ? Lang.F("unit.speed", v.cruiseKmh) : null },
                { Lang.T("veh.cruise.up"), "cruiectrlinc", v.cruise, v.cruise ? Lang.F("unit.speed", v.cruiseKmh) : null },
                { Lang.T("veh.retarder.down"), "retarderdown", v.retarder > 0, v.retarder + "/" + v.retarderMax },
                { Lang.T("veh.retarder.up"), "retarderup", v.retarder > 0, v.retarder + "/" + v.retarderMax },
                { Lang.T("veh.motorbrake"), "motorbrake", v.motorBrake, null },
                { Lang.T("veh.parkbrake"), "parkingbrake", v.parkBrake, null },
                { Lang.T("veh.engine"), "engine", v.engine, null },
                { Lang.T("veh.difflock"), "diflock", v.diffLock, null },
                { Lang.T("veh.liftaxle"), "liftaxle", v.liftAxle, null },
                { Lang.T("veh.horn"), "horn", false, null },
                { Lang.T("veh.flash"), "lighthorn", false, null },
                { Lang.T("veh.quicksave"), "quicksave", false, null },
                { Lang.T("veh.screenshot"), "screenshot", false, null },
        };
        int cols = 4;
        float gap = 14, bw = (W - 2 * M - (cols - 1) * gap) / cols, bh = 112;
        viewport = new Box(0, HeadH - 6, W, H - HeadH + 6);
        int rows = (items.length + cols - 1) / cols;
        scrollMax = Math.max(0, rows * (bh + gap) + M - viewport.h + 6);
        scrollY = clampScroll(scrollY);
        g.clip(viewport.x, viewport.y, viewport.w, viewport.h);
        for (int i = 0; i < items.length; i++) {
            Object[] it = items[i];
            final String action = (String) it[1];
            Box r = new Box(M + (i % cols) * (bw + gap), HeadH + (i / cols) * (bh + gap) - scrollY, bw, bh);
            boolean has = State.keys.containsKey(action);
            Btn b = add(r, (String) it[0], has ? (String) it[3] : Lang.T("veh.nokey"), (Boolean) it[2], () -> cmd(action));
            b.enabled = has;
            if (action.equals(flashAction) && State.now() - flashTick < 250) b.on = !b.on;
            if (r.bottom() > viewport.y && r.y < viewport.bottom()) drawCard(b);
        }
        g.unclip();
        drawScrollHint();
    }

    private void drawScrollHint() {
        if (scrollMax <= 0) return;
        float vh = viewport.h - 20, th = Math.max(40, vh * viewport.h / (viewport.h + scrollMax));
        float ty = viewport.y + 10 + (vh - th) * (scrollY / scrollMax);
        g.round(argb(90, 255, 255, 255), W - 7, ty, 4, th, 2);
    }

    // ---------------- stan pojazdu ----------------

    private void drawInfo() {
        header(Lang.T("info.title"), null, () -> go(Screen.Menu));
        Vehicle v = State.veh;
        if (v == null) { g.textMid(Lang.T("info.nodata"), fCardT, TEXT_DIM, W / 2f, H / 2f); return; }
        float gap = 16, colW = (W - 2 * M - gap) / 2;
        Box left = new Box(M, HeadH, colW, H - HeadH - M), right = new Box(M + colW + gap, HeadH, colW, H - HeadH - M);
        g.panel(CARD, left, 22);
        g.panel(CARD, right, 22);
        float y = left.y + 22;
        y = gauge(left, y, Lang.T("info.fuel"), v.fuel, v.fuelCap, Lang.F("info.fuel.val", v.fuel, v.fuelCap, v.range));
        if (v.adBlueCap > 0) y = gauge(left, y, Lang.T("info.adblue"), v.adBlue, v.adBlueCap, Lang.F("info.adblue.val", v.adBlue, v.adBlueCap));
        infoLine(left, y, Lang.T("info.damage"), Lang.F("info.damage.truck", v.truckDmg)
                + (v.trailerDmg >= 0 ? "   " + Lang.F("info.damage.trailer", v.trailerDmg) : ""), v.truckDmg >= 10);
        float ry = right.y + 22;
        ry = infoLine(right, ry, Lang.T("info.air"), Lang.F("info.air.val", v.air), v.airWarn);
        ry = infoLine(right, ry, Lang.T("info.temps"), Lang.F("info.temps.val", v.oilTemp, v.waterTemp), false);
        if (v.cargo.length() > 0) ry = infoLine(right, ry, Lang.T("info.cargo"), Lang.F("info.cargo.val", v.cargo, v.cargoMass, v.cargoDmg), v.cargoDmg >= 5);
        infoLine(right, ry, Lang.T("info.odo"), Lang.F("unit.km", group(v.odometer)), false);
    }

    private float gauge(Box p, float y, String label, int val, int max, String text) {
        g.text(label, fCardS, TEXT_DIM, p.x + 24, y);
        float frac = max > 0 ? Math.max(0, Math.min(1f, (float) val / max)) : 0;
        float bx = p.x + 24, bw = p.w - 48;
        g.round(argb(50, 255, 255, 255), bx, y + 34, bw, 16, 8);
        g.round(frac < 0.15f ? RED : frac < 0.35f ? AMBER : GREEN, bx, y + 34, Math.max(16, bw * frac), 16, 8);
        fitDraw(text, fCardS, 14, TEXT, bx, y + 58, bw);
        return y + 108;
    }

    private float infoLine(Box p, float y, String label, String text, boolean warn) {
        g.text(label, fCardS, TEXT_DIM, p.x + 24, y);
        fitDraw(text, fCardT, 16, warn ? RED : TEXT, p.x + 24, y + 28, p.w - 48);
        return y + 84;
    }

    // ---------------- wybor celu: listy przewijane palcem ----------------

    interface PickHandler { void pick(Item it); }

    private void drawList(String title, Item[] items, PickHandler pick, String firstExtra) {
        final Screen back = screen == Screen.Countries ? Screen.Menu : screen == Screen.Cities ? Screen.Countries : Screen.Cities;
        header(title, items == null ? null : Integer.toString(items.length), () -> go(back));
        if (manualDest && screen == Screen.Countries) {
            float w = g.textW(Lang.T("dest.cancel"), fBtnT) + 48;
            Btn c = add(new Box(W - M - w, 18, w, 56), Lang.T("dest.cancel"), null, false, () -> { net.send("D||"); manualDest = false; go(Screen.Map); });
            c.plain = true;
            g.round(isPressed(c) ? rgb(150, 40, 40) : rgb(120, 32, 34), c.r, 28);
            g.textMid(c.text, fBtnT, WHITE, c.r.cx(), c.r.cy());
        }
        if (items == null) {
            float a = (State.now() % 1000) / 1000f * 360;
            g.arc(ACCENT, 6, W / 2f, H / 2f - 20, 28, a, 270);
            g.textMid(Lang.T("list.loading"), fCardS, TEXT_DIM, W / 2f, H / 2f + 40);
            return;
        }
        List<Item> all = new ArrayList<>();
        if (firstExtra != null) { Item e = new Item(); e.token = ""; e.name = firstExtra; all.add(e); }
        for (Item it : items) all.add(it);
        int cols = W > 900 ? 2 : 1;
        float gap = 12, rh = 78, cw = (W - 2 * M - (cols - 1) * gap) / cols;
        viewport = new Box(0, HeadH - 6, W, H - HeadH + 6);
        int rows = (all.size() + cols - 1) / cols;
        scrollMax = Math.max(0, rows * (rh + gap) + M - viewport.h + 6);
        scrollY = clampScroll(scrollY);
        g.clip(viewport.x, viewport.y, viewport.w, viewport.h);
        for (int i = 0; i < all.size(); i++) {
            final Item it = all.get(i);
            Box r = new Box(M + (i % cols) * (cw + gap), HeadH + (i / cols) * (rh + gap) - scrollY, cw, rh);
            Btn b = add(r, it.name, null, false, () -> pick.pick(it));
            b.row = true;
            if (r.bottom() > viewport.y && r.y < viewport.bottom()) drawCard(b);
        }
        g.unclip();
        drawScrollHint();
    }

    private void pickCountry(Item it) { pickedCountry = it.token; net.send("Q|cities|" + it.token); go(Screen.Cities); }

    private void pickCity(Item it) {
        pickedCity = it.token; pickedCityName = it.name;
        net.send("Q|companies|" + it.token);
        go(Screen.Companies);
    }

    private void pickCompany(Item it) {
        net.send("D|" + it.token + "|" + pickedCity);
        manualDest = true;
        go(Screen.Map);
    }

    // ---------------- ustawienia ----------------

    private void drawSettings() {
        header(Lang.T("set.title"), null, () -> go(Screen.Menu));
        float gap = 16, cw = (W - 2 * M - 2 * gap) / 3, ch = (H - HeadH - M - gap) / 2;
        Btn b;
        b = add(cell(0, 0, cw, ch, gap), Lang.T("menu.voice"), Speaker.muted ? Lang.T("voice.off") : Lang.T("voice.on"), !Speaker.muted, this::toggleMute);
        b.icon = (r, c) -> Icons.menuSpeaker(g, r.cx(), r.cy(), r.w, c, Speaker.muted);
        drawCard(b);

        // glosnosc: karta z przyciskami - i +
        Box vb = cell(1, 0, cw, ch, gap);
        g.round(0x28000000, vb.x, vb.y + 3, vb.w, vb.h, 20);
        g.round(CARD, vb, 20);
        g.textMid(Lang.T("and.set.vol"), fCardT, TEXT, vb.cx(), vb.y + 40);
        int vol = Speaker.volume();
        float sx = vb.x + 24, sw = vb.w - 48;
        for (int i = 0; i < 10; i++) {
            float bh = 10 + i * 4;
            g.round(i < vol ? ACCENT : argb(50, 255, 255, 255), sx + i * sw / 10 + 2, vb.y + 118 - bh, sw / 10 - 4, bh, 3);
        }
        Btn minus = add(new Box(vb.x + 16, vb.bottom() - 92, vb.w / 2 - 24, 76), "", null, false, () -> setVol(Speaker.volume() - 1));
        Btn plus = add(new Box(vb.cx() + 8, vb.bottom() - 92, vb.w / 2 - 24, 76), "", null, false, () -> setVol(Speaker.volume() + 1));
        for (Btn pb : new Btn[] { minus, plus }) {
            g.round(isPressed(pb) ? CARD_PRESSED : CARD_HI, pb.r, 18);
            Icons.plusMinus(g, pb.r.cx(), pb.r.cy(), 40, TEXT, pb == plus);
        }

        b = add(cell(2, 0, cw, ch, gap), Lang.T("set.view"), MapGL.show3D ? Lang.T("set.view.tilt") : Lang.T("set.view.top"), MapGL.show3D, () -> {
            MapGL.show3D = !MapGL.show3D;
            act.prefs().edit().putBoolean("show3d", MapGL.show3D).apply();
        });
        b.icon = (r, c) -> Icons.menuView3d(g, r.cx(), r.cy(), r.w, c);
        drawCard(b);
        String conn = net.isUsb() ? Lang.T("and.conn.usb") : Lang.F("and.conn.wifi", net.host() == null || net.host().isEmpty() ? "?" : net.host());
        b = add(cell(0, 1, cw, ch, gap), Lang.T("and.conn"), conn, false, () -> act.runOnUiThread(act::showConnectionDialog));
        b.icon = (r, c) -> { if (net.isUsb()) Icons.menuUsb(g, r.cx(), r.cy(), r.w, c); else Icons.menuWifi(g, r.cx(), r.cy(), r.w, c); };
        drawCard(b);
        b = add(cell(1, 1, cw, ch, gap), Lang.T("set.fps"), showFps ? Lang.T("set.fps.on") : Lang.T("set.fps.off"), showFps, () -> showFps = !showFps);
        b.icon = (r, c) -> Icons.menuChart(g, r.cx(), r.cy(), r.w, c);
        drawCard(b);
        b = add(cell(2, 1, cw, ch, gap), Lang.T("and.menu.exit"), Lang.T("and.menu.exit.sub"), false, () -> act.runOnUiThread(act::confirmExit));
        b.icon = (r, c) -> Icons.menuPower(g, r.cx(), r.cy(), r.w, RED);
        drawCard(b);
    }

    private Box cell(int c, int r, float cw, float ch, float gap) { return new Box(M + c * (cw + gap), HeadH + r * (ch + gap), cw, ch); }

    private void setVol(int v) {
        Speaker.setVolume(v);
        act.prefs().edit().putInt("volume", Speaker.volume()).apply();
        Speaker.say("za");
    }
}
