// ETSNavi: przekaznik USB dla tabletu z Androidem (zamiast ActiveSync).
//
// Android 4.4 nie ma "adb reverse", wiec kierunek jest odwrocony: aplikacja na tablecie nasluchuje na 127.0.0.1:47001,
// przekaznik robi "adb forward tcp:47002 tcp:47001", laczy sie z tabletem, czeka na "H|android" (aplikacja slucha),
// laczy sie z serwerem ETSNavi na tym PC (127.0.0.1:47001: EtsServer albo Simulator) i przepycha bajty w obie strony.
// ETSNavi.exe uruchamia go w tle, gdy na stronie Nawigacja wybrany jest "Tablet Android".
//
// Uzycie: AdbRelay.exe [--adb <sciezka>] [--serial <nr>] [--server host:port] [--local 47002]
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

static class AdbRelay
{
    static string adb = null, serial = null, serverHost = "127.0.0.1";
    static int serverPort = 47001, localPort = 47002, devicePort = 47001;

    static void Log(string s) { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }

    static int Main(string[] args)
    {
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
        Lang.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang"), Environment.GetEnvironmentVariable("ETSNAVI_LANG") ?? "pl");
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--adb") adb = args[++i];
            else if (args[i] == "--serial") serial = args[++i];
            else if (args[i] == "--local") localPort = int.Parse(args[++i]);
            else if (args[i] == "--server")
            {
                string[] hp = args[++i].Split(':');
                serverHost = hp[0];
                if (hp.Length > 1) serverPort = int.Parse(hp[1]);
            }
            else { Console.WriteLine("AdbRelay.exe [--adb <adb.exe>] [--serial <nr>] [--server host:port] [--local 47002]"); return 2; }
        }
        if (string.IsNullOrEmpty(adb)) adb = FindAdb();
        try { Console.Title = "ETSNavi AdbRelay"; } catch { }
        Log(Lang.F("usb.start", serverHost + ":" + serverPort));
        Log(Lang.F("usb.adb", adb));

        string lastState = "";
        while (true)
        {
            string state = Cycle();
            if (state != lastState) { Log(state); lastState = state; }
            Thread.Sleep(1000);
        }
    }

    public static string FindAdb()
    {
        foreach (string v in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            string d = Environment.GetEnvironmentVariable(v);
            if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, @"platform-tools\adb.exe"))) return Path.Combine(d, @"platform-tools\adb.exe");
        }
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk\platform-tools\adb.exe");
        if (File.Exists(local)) return local;
        string here = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"platform-tools\adb.exe");
        if (File.Exists(here)) return here;
        return "adb";
    }

    static int Adb(string args, out string output)
    {
        var psi = new ProcessStartInfo(adb, (serial != null ? "-s " + serial + " " : "") + args);
        psi.UseShellExecute = false; psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        try
        {
            using (var p = Process.Start(psi))
            {
                var err = p.StandardError.ReadToEndAsync();
                output = p.StandardOutput.ReadToEnd() + err.Result;
                p.WaitForExit(10000);
                return p.ExitCode;
            }
        }
        catch (Exception e) { output = e.Message; return -1; }
    }

    static bool forwarded;

    // jeden cykl: polacz tablet z serwerem i przepychaj dane do zerwania; zwraca opis stanu do dziennika
    static string Cycle()
    {
        string o;
        if (!forwarded)
        {
            if (Adb("forward tcp:" + localPort + " tcp:" + devicePort, out o) != 0)
                return Lang.F("usb.wait_tablet", o.Trim().Replace("\r", "").Replace("\n", " "));
            forwarded = true;
        }

        TcpClient dev = new TcpClient();
        try { dev.Connect("127.0.0.1", localPort); }
        catch (Exception) { forwarded = false; dev.Close(); return Lang.F("usb.wait_tablet", "adb forward"); }

        // aplikacja po polaczeniu przedstawia sie "H|android"; adb zamyka gniazdo od razu, gdy nikt nie slucha
        string hello = ReadLine(dev, 3000);
        if (hello == null)
        {
            dev.Close();
            Adb("get-state", out o);
            if (!o.Trim().StartsWith("device")) { forwarded = false; return Lang.T("usb.wait_cable"); }
            return Lang.T("usb.wait_app");
        }
        if (!hello.StartsWith("H|")) { dev.Close(); return Lang.F("usb.bad_reply", hello); }

        TcpClient srv = new TcpClient();
        try { srv.Connect(serverHost, serverPort); }
        catch (Exception)
        {
            try { byte[] b = Encoding.UTF8.GetBytes("AS|noserver\n"); dev.GetStream().Write(b, 0, b.Length); Thread.Sleep(300); } catch { }
            dev.Close(); srv.Close();
            return Lang.F("usb.no_server", serverHost + ":" + serverPort);
        }
        dev.NoDelay = true; srv.NoDelay = true;
        Log(Lang.T("usb.connected"));

        var done = new ManualResetEvent(false);
        Pipe(dev, srv, done);
        Pipe(srv, dev, done);
        done.WaitOne();
        try { dev.Close(); } catch { }
        try { srv.Close(); } catch { }
        return Lang.T("usb.lost");
    }

    static string ReadLine(TcpClient c, int timeoutMs)
    {
        try
        {
            c.ReceiveTimeout = timeoutMs;
            var s = c.GetStream();
            var sb = new StringBuilder();
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0) return null;
                if (b == '\n') { c.ReceiveTimeout = 0; return sb.ToString().TrimEnd('\r'); }
                sb.Append((char)b);
                if (sb.Length > 200) return sb.ToString();
            }
        }
        catch (Exception) { return null; }
    }

    static void Pipe(TcpClient from, TcpClient to, ManualResetEvent done)
    {
        var t = new Thread(() =>
        {
            byte[] buf = new byte[16384];
            try
            {
                var a = from.GetStream(); var b = to.GetStream();
                int n;
                while ((n = a.Read(buf, 0, buf.Length)) > 0) b.Write(buf, 0, n);
            }
            catch { }
            done.Set();
        });
        t.IsBackground = true;
        t.Start();
    }
}
