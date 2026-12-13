// Wspolny serwer TCP dla nawigacji (symulator i serwer ETS2).
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public class Server
{
    readonly TcpListener listener;
    readonly List<TcpClient> clients = new List<TcpClient>();
    List<string> welcome;

    // Obsluga polecen z nawigacji (C|, Q|, D| ...); zwraca odpowiedz dla tej nawigacji albo null
    public Func<string, string> OnLine;

    // Linie wysylane kazdej nowo podlaczonej nawigacji (np. aktualna trasa)
    public void SetWelcome(List<string> lines) { lock (clients) welcome = lines; }

    public Server(int port, List<string> welcomeLines)
    {
        welcome = welcomeLines;
        listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        var t = new Thread(AcceptLoop); t.IsBackground = true; t.Start();
    }

    public int Count { get { lock (clients) return clients.Count; } }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetHandleInformation(IntPtr h, int mask, int flags);

    // gniazdo nie moze przejsc do procesow potomnych (router Node): inaczej po zamknieciu serwera
    // port zostaje zajety, dopoki router sie nie zakonczy
    public static void NoInherit(Socket s) { try { SetHandleInformation(s.Handle, 1, 0); } catch { } }

    void AcceptLoop()
    {
        while (true)
        {
            TcpClient c = listener.AcceptTcpClient();
            c.NoDelay = true;
            Log(Lang.F("srv.nav_connected", c.Client.RemoteEndPoint));
            try
            {
                var sb = new StringBuilder();
                List<string> w;
                lock (clients) w = welcome;
                foreach (string l in w) sb.Append(l).Append('\n');
                byte[] b = Encoding.UTF8.GetBytes(sb.ToString());
                c.GetStream().Write(b, 0, b.Length);
            }
            catch { c.Close(); continue; }
            lock (clients) clients.Add(c);
            var rt = new Thread(() => ReadLoop(c)); rt.IsBackground = true; rt.Start();
        }
    }

    void ReadLoop(TcpClient c)
    {
        try
        {
            var rd = new System.IO.StreamReader(c.GetStream(), Encoding.UTF8);
            string line;
            while ((line = rd.ReadLine()) != null)
            {
                if (line.StartsWith("S|")) { Log("[nawi] " + line); continue; }   // statystyki
                if (line.StartsWith("E|")) { Log(Lang.F("srv.nav_error", line.Substring(2))); continue; }   // wyjatek na nawigacji
                var h = OnLine;
                if (h == null) { Log("[nawi] " + line); continue; }
                string reply = null;
                try { reply = h(line); } catch (Exception e) { Log(Lang.F("srv.handler_error", line, e.Message)); }
                if (reply != null)
                {
                    byte[] b = Encoding.UTF8.GetBytes(reply + "\n");
                    lock (c) c.GetStream().Write(b, 0, b.Length);
                }
            }
        }
        catch { }
        Drop(c);
    }

    void Drop(TcpClient c)
    {
        lock (clients) { if (!clients.Remove(c)) return; }
        try { c.Close(); } catch { }
        Log(Lang.T("srv.nav_disconnected"));
    }

    public void Broadcast(string line)
    {
        byte[] b = Encoding.UTF8.GetBytes(line + "\n");
        TcpClient[] list;
        lock (clients) list = clients.ToArray();
        foreach (var c in list)
        {
            try { lock (c) c.GetStream().Write(b, 0, b.Length); }
            catch { Drop(c); }
        }
    }

    public static void Log(string s) { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }

    // Czeka do 15 s na polaczenie nawigacji i wysyla jej "Q" (zamkniecie aplikacji, np. przed wgraniem nowej wersji).
    public static int SendQuit(int port)
    {
        var l = new TcpListener(IPAddress.Any, port);
        l.Start();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 15000)
        {
            if (!l.Pending()) { Thread.Sleep(100); continue; }
            using (TcpClient c = l.AcceptTcpClient())
            {
                byte[] b = Encoding.UTF8.GetBytes("Q\n");
                c.GetStream().Write(b, 0, b.Length);
                Thread.Sleep(500);
            }
            l.Stop();
            Console.WriteLine(Lang.T("srv.quit_sent"));
            return 0;
        }
        l.Stop();
        Console.WriteLine(Lang.T("srv.quit_noconn"));
        return 1;
    }
}

