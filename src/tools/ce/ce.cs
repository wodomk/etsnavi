// ce: sterowanie nawigacjami WinCE przez agenta ceagent (zamiennik RAPI, dziala tez na Larku).
//
//   ce hub                         wezel: czeka na agentow (port 47100) i polecenia z ce (127.0.0.1:47101)
//   ce devices                     podlaczone nawigacje
//   ce [-d nazwa] info | ps | ping | reboot | quit-agent
//   ce [-d nazwa] ls <katalog> [wzorzec]
//   ce [-d nazwa] pull <plik_nawi> <plik_pc>      push <plik_pc> <plik_nawi>
//   ce [-d nazwa] mkdir <kat> | rm <sciezka> [-r] | mv <z> <do>
//   ce [-d nazwa] run <exe> [argumenty]           kill <nazwa.exe | pid_hex>
//   ce [-d nazwa] reg <HKLM\klucz> [glebokosc]    regset <klucz> <nazwa> <sz|dword> <wartosc>   regdel <klucz> <nazwa>
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

class Device
{
    public string Name, Exe;
    public NetworkStream S;
    public TcpClient C;
    public readonly object Lock = new object();
    public DateTime Since = DateTime.Now;
}

static class Ce
{
    const int DevPort = 47100, CliPort = 47101;
    static readonly List<Device> devices = new List<Device>();
    static int nextId = 1;

    static int Main(string[] argv)
    {
        Lang.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang"), Environment.GetEnvironmentVariable("ETSNAVI_LANG") ?? "pl");
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
        var a = new List<string>(argv);
        string dev = "-";
        int di = a.IndexOf("-d");
        if (di >= 0 && di + 1 < a.Count) { dev = a[di + 1]; a.RemoveRange(di, 2); }
        if (a.Count == 0) { Console.WriteLine("ce hub | devices | info | ls | pull | push | mkdir | rm | mv | run | ps | kill | reg | regset | regdel | reboot | quit-agent"); return 2; }
        if (a[0] == "hub") { Hub(); return 0; }
        try { return Client(dev, a); }
        catch (SocketException) { Console.Error.WriteLine("BLAD: wezel nie dziala. Uruchom: bin\\ce.exe hub"); return 1; }
    }

    // ---------------- klient ----------------
    static int Client(string dev, List<string> a)
    {
        string op = a[0];
        byte[] data = new byte[0];
        var args = new List<string>(a.GetRange(1, a.Count - 1));
        string pullTo = null;
        if (op == "push") { data = File.ReadAllBytes(args[0]); args.RemoveAt(0); }
        if (op == "pull") { pullTo = args[1]; args.RemoveAt(1); }
        if (op == "quit-agent") op = "quit";

        using (var c = new TcpClient("127.0.0.1", CliPort))
        {
            NetworkStream s = c.GetStream();
            byte[] argb = Encoding.UTF8.GetBytes(string.Join("\t", args.ToArray()));
            byte[] head = Encoding.UTF8.GetBytes("CLI " + dev + " " + op + " " + argb.Length + " " + data.Length + "\n");
            s.Write(head, 0, head.Length); s.Write(argb, 0, argb.Length); s.Write(data, 0, data.Length);
            string[] r = ReadLine(s).Split(' ');
            byte[] res = ReadExact(s, int.Parse(r[2]));
            bool ok = r[1] == "1";
            if (ok && pullTo != null) { File.WriteAllBytes(pullTo, res); Console.WriteLine("pobrano " + res.Length + " B -> " + pullTo); }
            else
            {
                string txt = Encoding.UTF8.GetString(res);
                if (ok) Console.Write(txt.EndsWith("\n") || txt.Length == 0 ? txt : txt + "\n");
                else Console.Error.WriteLine("BLAD: " + txt);
            }
            return ok ? 0 : 1;
        }
    }

    // ---------------- wezel ----------------
    static void Hub()
    {
        // port zajety: dziala juz inny wezel (np. drugi ETSNavi albo reczne "ce.exe hub"); kod 3, ETSNavi sprobuje pozniej
        TcpListener devL, cliL;
        try
        {
            devL = new TcpListener(IPAddress.Any, DevPort); devL.Start();
            cliL = new TcpListener(IPAddress.Loopback, CliPort); cliL.Start();
        }
        catch (SocketException)
        {
            Log(Lang.F("hub.port_busy", DevPort, CliPort));
            Environment.Exit(3);
            return;
        }
        Log(Lang.F("hub.started", DevPort, CliPort));
        new Thread(() =>
        {
            while (true)
            {
                TcpClient c = devL.AcceptTcpClient();
                new Thread(() => AcceptDevice(c)) { IsBackground = true }.Start();
            }
        }) { IsBackground = true }.Start();
        while (true)
        {
            TcpClient c = cliL.AcceptTcpClient();
            new Thread(() => HandleClient(c)) { IsBackground = true }.Start();
        }
    }

    static void AcceptDevice(TcpClient c)
    {
        try
        {
            c.NoDelay = true;
            NetworkStream s = c.GetStream();
            string[] h = ReadLine(s).Split(' ');
            if (h[0] != "HELLO") { c.Close(); return; }
            var d = new Device { Name = h[1], Exe = h.Length > 2 ? h[2].Replace('?', ' ') : "", S = s, C = c };
            lock (devices)
            {
                // nie wyrzucamy starego polaczenia o tej samej nazwie (dwa agenty wyrzucalyby sie nawzajem w kolko);
                // martwe polaczenia odpadaja przy pierwszym bledzie, polecenia ida do najnowszego
                devices.Add(d);
            }
            Log(Lang.F("hub.agent", d.Name, d.Exe));
        }
        catch { c.Close(); }
    }

    static void HandleClient(TcpClient c)
    {
        try
        {
            NetworkStream s = c.GetStream();
            string[] h = ReadLine(s).Split(' ');
            string dev = h[1], op = h[2];
            byte[] argb = ReadExact(s, int.Parse(h[3])), data = ReadExact(s, int.Parse(h[4]));
            bool ok; byte[] res;
            if (op == "devices")
            {
                var sb = new StringBuilder();
                lock (devices) foreach (var d in devices) sb.AppendLine(d.Name + "  od " + d.Since.ToString("HH:mm:ss") + "  " + d.Exe);
                ok = true; res = Encoding.UTF8.GetBytes(sb.Length == 0 ? "brak polaczonych nawigacji\n" : sb.ToString());
            }
            else
            {
                Device d = null;
                lock (devices)
                {
                    if (dev == "-") d = devices.Count > 0 ? devices[devices.Count - 1] : null;
                    else d = devices.Find(x => x.Name.Equals(dev, StringComparison.OrdinalIgnoreCase));
                }
                if (d == null) { ok = false; res = Encoding.UTF8.GetBytes("nawigacja niepolaczona (agent ceagent nie dziala albo brak ActiveSync)"); }
                else
                {
                    try { ok = Forward(d, op, argb, data, out res); }
                    catch (Exception e)
                    {
                        lock (devices) devices.Remove(d);
                        ok = false; res = Encoding.UTF8.GetBytes("polaczenie z nawigacja przerwane: " + e.Message);
                    }
                }
            }
            byte[] head = Encoding.UTF8.GetBytes("RES " + (ok ? "1" : "0") + " " + res.Length + "\n");
            s.Write(head, 0, head.Length); s.Write(res, 0, res.Length);
        }
        catch { }
        finally { c.Close(); }
    }

    static bool Forward(Device d, string op, byte[] argb, byte[] data, out byte[] res)
    {
        lock (d.Lock)
        {
            int id = Interlocked.Increment(ref nextId);
            byte[] head = Encoding.UTF8.GetBytes("REQ " + id + " " + op + " " + argb.Length + " " + data.Length + "\n");
            d.S.Write(head, 0, head.Length); d.S.Write(argb, 0, argb.Length); d.S.Write(data, 0, data.Length);
            while (true)
            {
                string[] r = ReadLine(d.S).Split(' ');
                byte[] b = ReadExact(d.S, int.Parse(r[3]));
                if (r[0] == "RES" && r[1] == id.ToString()) { res = b; return r[2] == "1"; }
            }
        }
    }

    // ---------------- wspolne ----------------
    static string ReadLine(Stream s)
    {
        var ms = new MemoryStream();
        while (true)
        {
            int b = s.ReadByte();
            if (b < 0) throw new IOException("koniec polaczenia");
            if (b == '\n') break;
            ms.WriteByte((byte)b);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    static byte[] ReadExact(Stream s, int n)
    {
        var b = new byte[n];
        int g = 0;
        while (g < n) { int r = s.Read(b, g, n - g); if (r <= 0) throw new IOException("koniec polaczenia"); g += r; }
        return b;
    }

    static void Log(string m) { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + m); }
}
