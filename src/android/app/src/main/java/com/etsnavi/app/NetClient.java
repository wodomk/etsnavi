package com.etsnavi.app;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.ConnectException;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.net.SocketTimeoutException;
import java.net.UnknownHostException;
import java.nio.charset.StandardCharsets;

// Polaczenie z PC (port src/device/etsnavi/NetClient.cs), dwa tryby:
//  - Wi-Fi: tablet laczy sie z serwerem ETSNavi na PC (host:47001), jak WinCE z ppp_peer.
//  - USB:   Android 4.4 nie ma "adb reverse", wiec tablet nasluchuje na 127.0.0.1:47001, a na PC
//           AdbRelay robi "adb forward tcp:47002 tcp:47001" i przepycha bajty do serwera (127.0.0.1:47001).
//           Po polaczeniu tablet wysyla "H|android", zeby przekaznik wiedzial, ze aplikacja slucha.
final class NetClient {
    static final int PORT = 47001;

    private volatile boolean running = true;
    private volatile boolean usb;
    private volatile String host;
    private volatile int generation;           // zmiana ustawien -> zerwij i polacz od nowa
    private final Object sendLock = new Object();
    private Socket sock;
    private OutputStream out;
    private ServerSocket server;
    private volatile int lastRx;

    NetClient(boolean usb, String host) {
        this.usb = usb;
        this.host = host;
        Thread t = new Thread(this::loop, "net");
        t.setDaemon(true);
        t.start();
    }

    boolean isUsb() { return usb; }
    String host() { return host; }

    void configure(boolean usb, String host) {
        this.usb = usb;
        this.host = host;
        generation++;
        close();
        closeServer();
    }

    void stop() {
        running = false;
        close();
        closeServer();
    }

    private void close() {
        synchronized (sendLock) {
            try { if (sock != null) sock.close(); } catch (IOException ignored) { }
            sock = null; out = null;
        }
        State.connected = false;
    }

    private synchronized void closeServer() {
        try { if (server != null) server.close(); } catch (IOException ignored) { }
        server = null;
    }

    void send(String line) {
        synchronized (sendLock) {
            if (out == null) return;
            try { out.write((line + "\n").getBytes(StandardCharsets.UTF_8)); out.flush(); }
            catch (IOException ignored) { }
        }
    }

    // wolane z watku rysowania: zerwij polaczenie, jesli dane przestaly naplywac
    void watchdog() {
        if (State.connected && State.now() - lastRx > 4000) close();
    }

    private ServerSocket listener() throws IOException {
        synchronized (this) {
            if (server == null || server.isClosed()) {
                ServerSocket s = new ServerSocket();
                s.setReuseAddress(true);
                s.bind(new InetSocketAddress(InetAddress.getByName("127.0.0.1"), PORT), 1);
                s.setSoTimeout(1000);
                server = s;
            }
            return server;
        }
    }

    private void loop() {
        byte[] buf = new byte[8192];
        byte[] line = new byte[65536];
        while (running) {
            int gen = generation;
            try {
                Socket c;
                if (usb) {
                    State.status = Lang.T("and.usb.wait");
                    c = null;
                    while (running && gen == generation && c == null) {
                        try { c = listener().accept(); }
                        catch (SocketTimeoutException ignored) { }
                    }
                    if (c == null) continue;
                } else {
                    String h = host;
                    if (h == null || h.trim().length() == 0) {
                        State.status = Lang.T("and.wifi.nohost");
                        Thread.sleep(1000);
                        continue;
                    }
                    // "192.168.1.10" albo "192.168.1.10:47011" (inny port, np. symulator)
                    h = h.trim();
                    int port = PORT, colon = h.lastIndexOf(':');
                    if (colon > 0) { port = Integer.parseInt(h.substring(colon + 1).trim()); h = h.substring(0, colon).trim(); }
                    State.status = Lang.F("net.connecting", h, port);
                    c = new Socket();
                    c.connect(new InetSocketAddress(h, port), 4000);
                }
                c.setTcpNoDelay(true);
                lastRx = State.now();
                synchronized (sendLock) { sock = c; out = c.getOutputStream(); }
                if (usb) send("H|android");
                State.onConnected();
                State.status = Lang.T("net.connected");
                InputStream s = c.getInputStream();
                int len = 0;
                while (running) {
                    int n = s.read(buf);
                    if (n <= 0) break;
                    lastRx = State.now();
                    for (int i = 0; i < n; i++) {
                        byte b = buf[i];
                        if (b == '\n') {
                            int l = len > 0 && line[len - 1] == '\r' ? len - 1 : len;
                            try { State.handle(new String(line, 0, l, StandardCharsets.UTF_8)); } catch (Exception ignored) { }
                            len = 0;
                        } else if (len < line.length) line[len++] = b;
                    }
                }
                if (State.status.equals(Lang.T("net.connected"))) State.status = Lang.T("net.broken");
            } catch (ConnectException e) {
                State.status = Lang.T("net.refused");
            } catch (UnknownHostException e) {
                State.status = Lang.T("and.wifi.badhost");
            } catch (SocketTimeoutException e) {
                State.status = Lang.F("and.wifi.timeout", host);
            } catch (Exception e) {
                State.status = Lang.T("net.broken");
            }
            close();
            if (running) try { Thread.sleep(1000); } catch (InterruptedException ignored) { }
        }
        closeServer();
    }
}
