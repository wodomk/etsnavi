package com.etsnavi.app;

import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;

import java.io.File;
import java.io.FileInputStream;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

// Lektor (port src/device/etsnavi/Speaker.cs): nagrania voice/<nazwa>.wav sklejane w jeden dzwiek i odtwarzane AudioTrack.
final class Speaker {
    private Speaker() { }

    private static final ArrayDeque<String[]> queue = new ArrayDeque<>();
    private static final Map<String, byte[]> cache = new HashMap<>();
    private static File dir;
    static volatile boolean muted;
    private static volatile int volume = 10;     // 0..10, glosnosc aplikacji (systemowa: przyciski tabletu)

    static void init(File voiceDir, boolean mute, int vol) {
        dir = voiceDir;
        muted = mute;
        volume = Math.max(0, Math.min(10, vol));
        Thread t = new Thread(Speaker::loop, "speaker");
        t.setDaemon(true);
        t.start();
    }

    static boolean available() { return dir != null && dir.isDirectory(); }

    static int volume() { return volume; }
    static void setVolume(int v) { volume = Math.max(0, Math.min(10, v)); }

    static void say(String seq) {
        if (!available() || muted) return;
        String[] s = seq.split("\\.");          // nazwy plikow bez .wav (TomTom: "00", AutoMapa: "w_prawo")
        synchronized (queue) {
            while (queue.size() > 1) queue.poll();      // nie zalegac starymi komunikatami
            queue.add(s);
            queue.notifyAll();
        }
    }

    private static void loop() {
        while (true) {
            String[] s;
            try {
                synchronized (queue) {
                    while (queue.isEmpty()) queue.wait();
                    s = queue.poll();
                }
            } catch (InterruptedException e) { return; }
            try { play(s); } catch (Exception ignored) { }
        }
    }

    private static int u16(byte[] b, int p) { return (b[p] & 0xff) | ((b[p + 1] & 0xff) << 8); }
    private static int u32(byte[] b, int p) { return u16(b, p) | (u16(b, p + 2) << 16); }

    // pliki maja kanoniczny naglowek 44 B (src/tools/voice/extract.mjs), ten sam format w obrebie glosu
    private static void play(String[] names) throws Exception {
        List<byte[]> parts = new ArrayList<>();
        int total = 0;
        byte[] header = null;
        for (String n : names) {
            byte[] w;
            if (cache.containsKey(n)) w = cache.get(n);
            else {
                File f = new File(dir, n + ".wav");
                w = f.isFile() ? readAll(f) : null;
                cache.put(n, w);
            }
            if (w == null || w.length <= 44) continue;
            if (header == null) header = w;
            parts.add(w);
            total += w.length - 44;
        }
        if (header == null || total == 0) return;
        int channels = u16(header, 22), rate = u32(header, 24), bits = u16(header, 34);
        byte[] pcm = new byte[total];
        int p = 0;
        for (byte[] w : parts) { System.arraycopy(w, 44, pcm, p, w.length - 44); p += w.length - 44; }

        int chCfg = channels == 2 ? AudioFormat.CHANNEL_OUT_STEREO : AudioFormat.CHANNEL_OUT_MONO;
        int enc = bits == 8 ? AudioFormat.ENCODING_PCM_8BIT : AudioFormat.ENCODING_PCM_16BIT;
        int frame = channels * (bits / 8);
        int size = total - total % frame;
        AudioTrack at = new AudioTrack(AudioManager.STREAM_MUSIC, rate, chCfg, enc, Math.max(size, 4096), AudioTrack.MODE_STATIC);
        try {
            at.write(pcm, 0, size);
            float g = volume / 10f;
            at.setStereoVolume(g, g);
            at.play();
            long ms = (long) size * 1000 / ((long) rate * frame);
            Thread.sleep(ms + 80);
            at.stop();
        } finally {
            at.release();
        }
    }

    private static byte[] readAll(File f) throws Exception {
        try (FileInputStream in = new FileInputStream(f)) {
            byte[] b = new byte[(int) f.length()];
            int got = 0;
            while (got < b.length) { int n = in.read(b, got, b.length - got); if (n <= 0) break; got += n; }
            return b;
        }
    }
}
