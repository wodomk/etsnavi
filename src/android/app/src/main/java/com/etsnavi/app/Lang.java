package com.etsnavi.app;

import android.content.res.AssetManager;

import java.io.BufferedReader;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.util.Arrays;
import java.util.HashMap;
import java.util.Map;

// Tlumaczenia jak src/common/Lang.cs: assets device/<kod>.txt (z repo: lang/device) + android/<kod>.txt (dodatki Androida).
// Brakujace klucze biora sie z angielskiego, potem z polskiego.
public final class Lang {
    public static final String[] CODES = { "pl", "en", "de", "es", "fr", "ru" };

    public static volatile String code = "pl";
    private static volatile Map<String, String> text = new HashMap<>();
    private static volatile Map<String, String> fallback = new HashMap<>();
    private static AssetManager assets;

    private Lang() { }

    public static synchronized void load(AssetManager am, String c) {
        assets = am;
        if (Arrays.asList(CODES).indexOf(c) < 0) c = "en";
        Map<String, String> pl = readBoth("pl");
        Map<String, String> fb = new HashMap<>(pl);
        fb.putAll(readBoth("en"));
        fallback = fb;
        text = c.equals("pl") ? pl : readBoth(c);
        code = c;
    }

    public static void load(String c) { if (assets != null) load(assets, c); }

    private static Map<String, String> readBoth(String c) {
        Map<String, String> d = read("device/" + c + ".txt");
        d.putAll(read("android/" + c + ".txt"));
        return d;
    }

    private static Map<String, String> read(String file) {
        Map<String, String> d = new HashMap<>();
        try (InputStream in = assets.open(file);
             BufferedReader r = new BufferedReader(new InputStreamReader(in, "UTF-8"))) {
            String line;
            while ((line = r.readLine()) != null) {
                if (line.length() > 0 && line.charAt(0) == '﻿') line = line.substring(1);
                if (line.length() == 0 || line.charAt(0) == '#') continue;
                int i = line.indexOf('=');
                if (i <= 0) continue;
                d.put(line.substring(0, i).trim(), line.substring(i + 1).replace("\\n", "\n"));
            }
        } catch (Exception ignored) { }
        return d;
    }

    public static String T(String key) {
        String v = text.get(key);
        if (v != null && v.length() > 0) return v;
        v = fallback.get(key);
        return v != null ? v : key;
    }

    // jak string.Format w C#: {0}, {1}...
    public static String F(String key, Object... args) {
        String s = T(key);
        for (int i = 0; i < args.length; i++) s = s.replace("{" + i + "}", String.valueOf(args[i]));
        return s;
    }
}
