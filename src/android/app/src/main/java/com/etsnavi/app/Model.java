package com.etsnavi.app;

// Struktury danych z src/device/etsnavi/State.cs i InfoBar.cs
final class Model {
    private Model() { }

    static final class Telemetry {
        float speed, fuel, fuelCap, x, y, heading, distRemain, eta, nextDist;
        float scale = 1;              // skala odleglosci gry; nextDist jest w metrach swiata
        int limit, gear, rpm, routeIdx;
        String nextType = "", nextText = "", street = "";
        int stamp;                    // czas odbioru (uptime ms)
        long gameMinutes = -1;        // zegar gry (minuty od pn 00:00), -1 = brak
        Lane[] lanes;

        Telemetry copy() {
            Telemetry t = new Telemetry();
            t.speed = speed; t.fuel = fuel; t.fuelCap = fuelCap; t.x = x; t.y = y; t.heading = heading;
            t.distRemain = distRemain; t.eta = eta; t.nextDist = nextDist; t.scale = scale;
            t.limit = limit; t.gear = gear; t.rpm = rpm; t.routeIdx = routeIdx;
            t.nextType = nextType; t.nextText = nextText; t.street = street;
            t.stamp = stamp; t.gameMinutes = gameMinutes; t.lanes = lanes;
            return t;
        }
    }

    static final class Lane {
        static final int NONE = -99;
        int[] branches;   // 0 prosto, 1-4 w lewo (lekko, w lewo, ostro, zawroc), 11-14 w prawo, -1 wlaczenie
        int active;       // kierunek trasy tym pasem albo NONE
    }

    static final class Vehicle {
        boolean parking, low, high, beacon, hazard, wipers, engine, cruise, parkBrake, motorBrake, diffLock, liftAxle, airWarn;
        int cruiseKmh, retarder, retarderMax, fuel, fuelCap, range, adBlue, adBlueCap, air, oilTemp, waterTemp,
            truckDmg, trailerDmg, cargoDmg, odometer;
        String cargo = "", cargoMass = "";
    }

    static final class Item { String token, name; }

    static final class Road {
        final float[] xy;
        float minX, minY, maxX, maxY;

        Road(float[] xy) {
            this.xy = xy;
            minX = minY = Float.MAX_VALUE; maxX = maxY = -Float.MAX_VALUE;
            for (int i = 0; i < xy.length; i += 2) {
                minX = Math.min(minX, xy[i]); maxX = Math.max(maxX, xy[i]);
                minY = Math.min(minY, xy[i + 1]); maxY = Math.max(maxY, xy[i + 1]);
            }
        }
    }

    static final class MapLabel { float x, y; String text; }

    static final class InfoData {
        int deliveryMin = -1, restMin = -1, cruiseKmh;
        long income;
        String cargo = "", warn = "";
        float cargoKg, fuelAvg, fuelRange;
        boolean cruise, onJob;
    }

    static final class GameEvent {
        String kind;
        String[] p;
        int tick;
    }
}
