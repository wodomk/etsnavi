package com.etsnavi.app;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.SharedPreferences;
import android.media.AudioManager;
import android.os.Bundle;
import android.os.Environment;
import android.text.InputType;
import android.view.View;
import android.view.WindowManager;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.io.File;

// Ekran ETSNavi na tablecie z Androidem. Dane (mapa, lektor, grafiki) leza na karcie w /sdcard/etsnavi,
// wgrywa je src/android/deploy.ps1 (adb push), tak jak ETSNavi.exe wgrywa je na nawigacje z WinCE.
public class MainActivity extends Activity {
    private static NetClient net;            // jedno polaczenie na proces (przezywa obrot ekranu)
    private static MapStore map;
    private static boolean initDone;
    private File dataDir;
    private NavView view;
    private MapGL mapView;

    SharedPreferences prefs() { return getSharedPreferences("etsnavi", MODE_PRIVATE); }

    @Override
    protected void onCreate(Bundle b) {
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON | WindowManager.LayoutParams.FLAG_FULLSCREEN);
        setVolumeControlStream(AudioManager.STREAM_MUSIC);

        dataDir = new File(Environment.getExternalStorageDirectory(), "etsnavi");
        SharedPreferences p = prefs();
        if (!initDone) {
            Lang.load(getAssets(), p.getString("lang", "pl"));
            State.langListener = code -> prefs().edit().putString("lang", code).apply();
            map = MapStore.tryOpen(new File(dataDir, "map/europe.bin"));
            Speaker.init(new File(dataDir, "voice"), p.getBoolean("muted", false), p.getInt("volume", 10));
            net = new NetClient(p.getBoolean("usb", true), p.getString("host", ""));
            initDone = true;
        }
        // mapa na GPU pod spodem, panele (View z akceleracja sprzetowa) na wierzchu
        mapView = new MapGL(this, map);
        view = new NavView(this, net, map);
        android.widget.FrameLayout root = new android.widget.FrameLayout(this);
        root.addView(mapView);
        root.addView(view);
        setContentView(root);
        hideBars();
    }

    // brakujace dane na karcie (do pokazania na ekranie oczekiwania) albo null
    String missingData() {
        StringBuilder s = new StringBuilder();
        if (map == null) s.append("map/europe.bin");
        if (!Speaker.available()) s.append(s.length() > 0 ? ", " : "").append("voice/");
        if (s.length() == 0) return null;
        return Lang.F("and.missing", dataDir.getPath(), s.toString());
    }

    private void hideBars() {
        // API 19: pelny ekran "immersive sticky", paski systemu wysuwaja sie tylko po przeciagnieciu od krawedzi
        getWindow().getDecorView().setSystemUiVisibility(
                View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_FULLSCREEN
                        | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) hideBars();
    }

    /** mapa niewidoczna (menu): GL rysuje tylko na zadanie, zeby nie grzac tabletu */
    void setMapVisible(boolean on) {
        mapView.setRenderMode(on ? MapGL.RENDERMODE_CONTINUOUSLY : MapGL.RENDERMODE_WHEN_DIRTY);
    }

    @Override protected void onResume() { super.onResume(); mapView.onResume(); }
    @Override protected void onPause() { mapView.onPause(); super.onPause(); }

    @Override
    public void onBackPressed() { view.back(); }

    void confirmExit() {
        new AlertDialog.Builder(this)
                .setMessage(Lang.T("and.exit.q"))
                .setPositiveButton(Lang.T("and.yes"), (d, w) -> finish())
                .setNegativeButton(Lang.T("and.no"), null)
                .setOnDismissListener(d -> hideBars())
                .show();
    }

    void showConnectionDialog() {
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        int pad = (int) (16 * getResources().getDisplayMetrics().density);
        box.setPadding(pad, pad, pad, 0);
        TextView info = new TextView(this);
        info.setText(Lang.T("and.conn.info"));
        box.addView(info);
        final EditText ip = new EditText(this);
        ip.setHint("192.168.1.10");
        ip.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        ip.setSingleLine();
        ip.setText(net.host());
        box.addView(ip);

        new AlertDialog.Builder(this)
                .setTitle(Lang.T("and.conn"))
                .setView(box)
                .setPositiveButton(Lang.T("and.conn.usb"), (d, w) -> setConnection(true, ip.getText().toString().trim()))
                .setNeutralButton(Lang.T("and.conn.wifi.btn"), (d, w) -> setConnection(false, ip.getText().toString().trim()))
                .setNegativeButton(Lang.T("and.cancel"), null)
                .setOnDismissListener(d -> hideBars())
                .show();
    }

    private void setConnection(boolean usb, String host) {
        prefs().edit().putBoolean("usb", usb).putString("host", host).apply();
        net.configure(usb, host);
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        if (isFinishing()) {
            // zamkniecie przyciskiem X albo przez serwer (Q): koniec procesu, zeby zwolnic port i polaczenie
            net.stop();
            android.os.Process.killProcess(android.os.Process.myPid());
        }
    }
}
