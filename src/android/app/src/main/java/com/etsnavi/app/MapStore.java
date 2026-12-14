package com.etsnavi.app;

import java.io.File;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.nio.charset.StandardCharsets;
import java.util.ArrayDeque;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Map;

// Czytnik map/europe.bin (docs/dev/map-format.md, port src/device/etsnavi/MapStore.cs). Kafelki laduje watek w tle.
final class MapStore {
    static final class TileLine {
        byte cls, flags;      // flags: 1 = wielokat do wypelnienia, 2 = dziura
        short[] xy;           // pary (x, y) wzgledem rogu kafelka
        short minX, minY, maxX, maxY;
    }

    static final class TileLabel {
        int kind, rank;
        short x, y;
        String text;
    }

    static final class Tile {
        int tx, ty;
        TileLine[] lines;
        TileLabel[] labels;
        int lastUsed;
    }

    final int tileSize;
    private final File file;
    private final Map<Integer, long[]> index = new HashMap<>();     // offset, length
    private final Map<Integer, Tile> cache = new HashMap<>();
    private final ArrayDeque<Integer> pending = new ArrayDeque<>();
    private final HashSet<Integer> queued = new HashSet<>();
    private static final int MAX_CACHED = 120;                     // tablet ma wiecej pamieci niz WinCE (60)

    private static int key(int tx, int ty) { return (tx << 16) ^ (ty & 0xffff); }

    static MapStore tryOpen(File f) {
        if (!f.isFile()) return null;
        try { return new MapStore(f); } catch (Exception e) { return null; }
    }

    private MapStore(File f) throws IOException {
        file = f;
        try (RandomAccessFile r = new RandomAccessFile(f, "r")) {
            byte[] h = new byte[12];
            r.readFully(h);
            if (!new String(h, 0, 4, StandardCharsets.US_ASCII).equals("ETNM")) throw new IOException("zly plik mapy");
            tileSize = (h[6] & 0xff) | ((h[7] & 0xff) << 8);
            int n = (h[8] & 0xff) | ((h[9] & 0xff) << 8) | ((h[10] & 0xff) << 16) | ((h[11] & 0xff) << 24);
            byte[] idx = new byte[n * 12];
            r.readFully(idx);
            for (int i = 0, p = 0; i < n; i++, p += 12) {
                int tx = (short) ((idx[p] & 0xff) | (idx[p + 1] << 8));
                int ty = (short) ((idx[p + 2] & 0xff) | (idx[p + 3] << 8));
                long off = u32(idx, p + 4);
                long len = u32(idx, p + 8);
                index.put(key(tx, ty), new long[] { off, len });
            }
        }
        Thread t = new Thread(this::loadLoop, "map");
        t.setDaemon(true);
        t.start();
    }

    int tileCount() { return index.size(); }

    // kafelek z pamieci albo null (wtedy zleca wczytanie)
    Tile get(int tx, int ty) {
        int k = key(tx, ty);
        synchronized (cache) {
            Tile t = cache.get(k);
            if (t != null) { t.lastUsed = State.now(); return t; }
            if (!index.containsKey(k) || queued.contains(k)) return null;
            queued.add(k);
            pending.add(k);
            cache.notifyAll();
        }
        return null;
    }

    boolean exists(int tx, int ty) { return index.containsKey(key(tx, ty)); }

    private void loadLoop() {
        try (RandomAccessFile fs = new RandomAccessFile(file, "r")) {
            while (true) {
                int k;
                synchronized (cache) {
                    while (pending.isEmpty()) cache.wait();
                    k = pending.poll();
                }
                long[] e = index.get(k);
                byte[] buf = new byte[(int) e[1]];
                fs.seek(e[0]);
                fs.readFully(buf);
                Tile tile = parse(buf);
                tile.tx = (short) (k >> 16);
                tile.ty = (short) (k & 0xffff);
                tile.lastUsed = State.now();
                synchronized (cache) {
                    cache.put(k, tile);
                    queued.remove(k);
                    if (cache.size() > MAX_CACHED) evict();
                }
            }
        } catch (Exception ignored) { }
    }

    private void evict() {
        Integer oldestKey = null;
        int oldest = Integer.MAX_VALUE;
        for (Map.Entry<Integer, Tile> kv : cache.entrySet())
            if (kv.getValue().lastUsed < oldest) { oldest = kv.getValue().lastUsed; oldestKey = kv.getKey(); }
        if (oldestKey != null) cache.remove(oldestKey);
    }

    private static Tile parse(byte[] b) {
        int[] p = { 0 };
        Tile tile = new Tile();
        int nl = u16(b, p);
        tile.lines = new TileLine[nl];
        for (int i = 0; i < nl; i++) {
            TileLine l = new TileLine();
            l.cls = b[p[0]++]; l.flags = b[p[0]++];
            int n = u16(b, p);
            l.xy = new short[n * 2];
            short minX = Short.MAX_VALUE, minY = Short.MAX_VALUE, maxX = Short.MIN_VALUE, maxY = Short.MIN_VALUE;
            for (int j = 0; j < n; j++) {
                short x = i16(b, p), y = i16(b, p);
                l.xy[2 * j] = x; l.xy[2 * j + 1] = y;
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
            l.minX = minX; l.minY = minY; l.maxX = maxX; l.maxY = maxY;
            tile.lines[i] = l;
        }
        int nb = u16(b, p);
        tile.labels = new TileLabel[nb];
        for (int i = 0; i < nb; i++) {
            TileLabel lb = new TileLabel();
            lb.kind = b[p[0]++] & 0xff; lb.rank = b[p[0]++] & 0xff;
            lb.x = i16(b, p); lb.y = i16(b, p);
            int len = b[p[0]++] & 0xff;
            lb.text = new String(b, p[0], len, StandardCharsets.UTF_8);
            p[0] += len;
            tile.labels[i] = lb;
        }
        return tile;
    }

    private static long u32(byte[] b, int p) {
        return (b[p] & 0xffL) | ((b[p + 1] & 0xffL) << 8) | ((b[p + 2] & 0xffL) << 16) | ((b[p + 3] & 0xffL) << 24);
    }
    private static int u16(byte[] b, int[] p) { int v = (b[p[0]] & 0xff) | ((b[p[0] + 1] & 0xff) << 8); p[0] += 2; return v; }
    private static short i16(byte[] b, int[] p) { short v = (short) ((b[p[0]] & 0xff) | (b[p[0] + 1] << 8)); p[0] += 2; return v; }
}
