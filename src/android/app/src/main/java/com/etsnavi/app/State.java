package com.etsnavi.app;

import android.os.SystemClock;

import com.etsnavi.app.Model.*;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

// Wspolny stan (port src/device/etsnavi/State.cs): pisze watek sieci, czyta watek rysowania (pod lockiem SYNC).
final class State {
    private State() { }

    static final Object SYNC = new Object();
    static Telemetry tele;
    static List<Road> roads = new ArrayList<>();
    static List<MapLabel> labels = new ArrayList<>();
    static float[] route = new float[0];          // pary x,y
    private static float[] routeBuild = null;
    private static int routeBuildLen;
    static volatile boolean connected;
    static volatile String world = "";
    static volatile Vehicle veh;
    static volatile InfoData info;
    static volatile boolean enterHint;
    static final List<GameEvent> events = new ArrayList<>();
    static volatile Map<String, Boolean> keys = new HashMap<>();
    static volatile Item[] countries, cities, companies;
    static volatile String citiesOf = "", companiesOf = "";
    static volatile boolean quitRequested;
    static volatile String status = "";
    static volatile int routeGen;                 // nowa trasa (R0 / R): podglad calej trasy

    /** wywolywane przy zmianie jezyka (L|), zeby zapamietac go w ustawieniach */
    interface LangListener { void onLang(String code); }
    static volatile LangListener langListener;

    static int now() { return (int) SystemClock.uptimeMillis(); }

    private static float F(String s) { return Float.parseFloat(s); }
    private static int I(String s) { return Integer.parseInt(s.trim()); }

    private static float[] parsePoly(String s) {
        String[] pts = s.split(";");
        float[] r = new float[pts.length * 2];
        for (int i = 0; i < pts.length; i++) {
            int c = pts[i].indexOf(',');
            r[2 * i] = F(pts[i].substring(0, c));
            r[2 * i + 1] = F(pts[i].substring(c + 1));
        }
        return r;
    }

    // "2:2,12:" -> pasy od lewej
    private static Lane[] parseLanes(String s) {
        if (s.length() == 0) return null;
        String[] parts = s.split(",", -1);
        Lane[] r = new Lane[parts.length];
        for (int i = 0; i < parts.length; i++) {
            String[] ba = parts[i].split(":", -1);
            String[] bs = ba[0].split("\\.", -1);
            Lane l = new Lane();
            l.branches = new int[bs.length];
            for (int k = 0; k < bs.length; k++) l.branches[k] = bs[k].length() > 0 ? Integer.parseInt(bs[k]) : 0;
            l.active = ba.length > 1 && ba[1].length() > 0 ? Integer.parseInt(ba[1]) : Lane.NONE;
            r[i] = l;
        }
        return r;
    }

    private static Item[] parseItems(String s) {
        if (s.length() == 0) return new Item[0];
        String[] p = s.split(";", -1);
        Item[] r = new Item[p.length];
        for (int i = 0; i < p.length; i++) {
            int e = p[i].indexOf('=');
            Item it = new Item();
            it.token = e < 0 ? p[i] : p[i].substring(0, e);
            it.name = e < 0 ? p[i] : p[i].substring(e + 1);
            r[i] = it;
        }
        return r;
    }

    private static Vehicle parseVehicle(String[] f) {
        Vehicle v = new Vehicle();
        int i = 1;
        v.parking = f[i++].equals("1"); v.low = f[i++].equals("1"); v.high = f[i++].equals("1"); v.beacon = f[i++].equals("1"); v.hazard = f[i++].equals("1");
        v.wipers = f[i++].equals("1"); v.engine = f[i++].equals("1"); v.cruise = f[i++].equals("1"); v.cruiseKmh = I(f[i++]);
        v.retarder = I(f[i++]); v.retarderMax = I(f[i++]);
        v.parkBrake = f[i++].equals("1"); v.motorBrake = f[i++].equals("1"); v.diffLock = f[i++].equals("1"); v.liftAxle = f[i++].equals("1");
        v.fuel = I(f[i++]); v.fuelCap = I(f[i++]); v.range = I(f[i++]); v.adBlue = I(f[i++]); v.adBlueCap = I(f[i++]);
        v.air = I(f[i++]); v.airWarn = f[i++].equals("1"); v.oilTemp = I(f[i++]); v.waterTemp = I(f[i++]);
        v.truckDmg = I(f[i++]); v.trailerDmg = I(f[i++]);
        v.cargo = f[i++]; v.cargoMass = f[i++]; v.cargoDmg = I(f[i++]); v.odometer = I(f[i++]);
        return v;
    }

    static void onConnected() {
        synchronized (SYNC) {
            roads = new ArrayList<>(); labels = new ArrayList<>(); route = new float[0]; tele = null; world = ""; connected = true;
        }
    }

    static void handle(String line) {
        if (line.length() == 0) return;
        String[] f = line.split("\\|", -1);
        switch (f[0]) {
            case "T": {
                if (f.length < 17) return;
                Telemetry t = new Telemetry();
                t.speed = F(f[1]); t.limit = I(f[2]); t.gear = I(f[3]); t.rpm = I(f[4]);
                t.fuel = F(f[5]); t.fuelCap = F(f[6]); t.x = F(f[7]); t.y = F(f[8]); t.heading = F(f[9]);
                t.distRemain = F(f[10]); t.eta = F(f[11]); t.nextDist = F(f[12]);
                t.nextType = f[13]; t.nextText = f[14]; t.street = f[15]; t.routeIdx = I(f[16]);
                t.gameMinutes = f.length > 17 && f[17].length() > 0 ? Long.parseLong(f[17]) : -1;
                t.lanes = f.length > 18 ? parseLanes(f[18]) : null;
                t.scale = f.length > 19 && f[19].length() > 0 ? Math.max(1f, F(f[19])) : 1f;
                t.stamp = now();
                synchronized (SYNC) { tele = t; }
                break;
            }
            case "M": {
                Road r = new Road(parsePoly(f[1]));
                synchronized (SYNC) { List<Road> n = new ArrayList<>(roads); n.add(r); roads = n; }
                break;
            }
            case "P": {
                MapLabel l = new MapLabel(); l.x = F(f[1]); l.y = F(f[2]); l.text = f[3];
                synchronized (SYNC) { List<MapLabel> n = new ArrayList<>(labels); n.add(l); labels = n; }
                break;
            }
            case "R": {
                float[] r = parsePoly(f[1]);
                synchronized (SYNC) { route = r; }
                routeGen++;
                break;
            }
            case "R0":
                synchronized (SYNC) { routeBuild = new float[4096]; routeBuildLen = 0; route = new float[0]; }
                routeGen++;
                break;
            case "R+": {
                float[] add = parsePoly(f[1]);
                synchronized (SYNC) {
                    if (routeBuild == null) { routeBuild = new float[4096]; routeBuildLen = 0; }
                    if (routeBuildLen + add.length > routeBuild.length) {
                        float[] n = new float[Math.max(routeBuild.length * 2, routeBuildLen + add.length)];
                        System.arraycopy(routeBuild, 0, n, 0, routeBuildLen);
                        routeBuild = n;
                    }
                    System.arraycopy(add, 0, routeBuild, routeBuildLen, add.length);
                    routeBuildLen += add.length;
                    float[] r = new float[routeBuildLen];
                    System.arraycopy(routeBuild, 0, r, 0, routeBuildLen);
                    route = r;
                }
                break;
            }
            case "Q":
                quitRequested = true;
                break;
            case "W":
                world = f[1];
                break;
            case "L":
                if (f.length > 1) {
                    String c = f[1].trim();
                    if (c.length() > 0 && !c.equals(Lang.code)) {
                        Lang.load(c);
                        LangListener ll = langListener;
                        if (ll != null) ll.onLang(Lang.code);
                    }
                }
                break;
            case "V":
                Speaker.say(f[1]);
                break;
            case "VS":
                if (f.length >= 31) veh = parseVehicle(f);
                break;
            case "I":
                if (f.length >= 12) {
                    InfoData inf = new InfoData();
                    inf.deliveryMin = I(f[1]); inf.restMin = I(f[2]);
                    try { inf.income = Long.parseLong(f[3]); } catch (Exception ignored) { }
                    inf.cargo = f[4]; inf.cargoKg = F(f[5]); inf.fuelAvg = F(f[6]); inf.fuelRange = F(f[7]);
                    inf.cruise = f[8].equals("1"); inf.cruiseKmh = I(f[9]); inf.warn = f[10]; inf.onJob = f[11].equals("1");
                    info = inf;
                }
                break;
            case "EN":
                enterHint = f.length > 1 && f[1].equals("1");
                break;
            case "EV":
                if (f.length >= 2) {
                    GameEvent ev = new GameEvent();
                    ev.kind = f[1]; ev.tick = now();
                    ev.p = new String[f.length - 2];
                    System.arraycopy(f, 2, ev.p, 0, ev.p.length);
                    synchronized (SYNC) { events.add(ev); }
                    if (!Speaker.muted) Speaker.say("ding");
                }
                break;
            case "KB": {
                Map<String, Boolean> k = new HashMap<>();
                for (String a : f[1].split(",")) if (a.length() > 0) k.put(a, true);
                keys = k;
                break;
            }
            case "LC": countries = parseItems(f[1]); break;
            case "LT": citiesOf = f[1]; cities = parseItems(f[2]); break;
            case "LF": companiesOf = f[1]; companies = parseItems(f[2]); break;
            case "AS":                     // od przekaznika USB (AdbRelay): stan polaczenia z serwerem na PC
                if (f.length > 1 && f[1].equals("noserver")) status = Lang.T("net.refused");
                break;
        }
    }
}
