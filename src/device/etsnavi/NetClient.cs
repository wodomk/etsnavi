using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace EtsNavi
{
    // Laczy sie z PC (przez ActiveSync "ppp_peer"), czyta linie, w razie zerwania laczy ponownie.
    public class NetClient
    {
        readonly string host;
        readonly int port;
        volatile bool running = true;
        TcpClient client;
        NetworkStream stream;
        readonly object sendLock = new object();

        public NetClient(string host, int port)
        {
            this.host = host; this.port = port;
            var t = new Thread(Loop);
            t.IsBackground = true;
            t.Start();
        }

        public void Stop()
        {
            running = false;
            Close();
        }

        void Close()
        {
            lock (sendLock)
            {
                try { if (client != null) client.Close(); } catch { }
                client = null; stream = null;
            }
            State.Connected = false;
        }

        public void Send(string line)
        {
            lock (sendLock)
            {
                if (stream == null) return;
                try
                {
                    byte[] b = Encoding.UTF8.GetBytes(line + "\n");
                    stream.Write(b, 0, b.Length);
                }
                catch { }
            }
        }

        volatile int lastRx;

        // Wywolywane z UI: zrywa polaczenie, jesli dane przestaly naplywac.
        public void Watchdog()
        {
            if (State.Connected && Environment.TickCount - lastRx > 4000) Close();
        }

        void Loop()
        {
            byte[] buf = new byte[8192];
            byte[] line = new byte[65536];
            while (running)
            {
                try
                {
                    State.Status = Lang.F("net.connecting", host, port);
                    var c = new TcpClient();
                    c.Connect(host, port);
                    lastRx = Environment.TickCount;
                    lock (sendLock) { client = c; stream = c.GetStream(); }
                    State.OnConnected();
                    State.Status = Lang.T("net.connected");
                    int len = 0;
                    NetworkStream s = stream;
                    while (running)
                    {
                        int n = s.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        lastRx = Environment.TickCount;
                        for (int i = 0; i < n; i++)
                        {
                            byte b = buf[i];
                            if (b == (byte)'\n')
                            {
                                try { State.Handle(Encoding.UTF8.GetString(line, 0, len)); } catch { }
                                len = 0;
                            }
                            else if (len < line.Length) line[len++] = b;
                        }
                    }
                }
                catch (SocketException e)
                {
                    // zrozumialy komunikat zamiast tekstu bledu systemu (np. przy przelaczaniu serwer <-> symulator)
                    switch (e.ErrorCode)
                    {
                        case 10061: State.Status = Lang.T("net.refused"); break;
                        case 11001: case 11004:
                            State.Status = Lang.T("net.nohost"); break;
                        default: State.Status = Lang.F("net.error", e.ErrorCode); break;
                    }
                }
                catch (Exception)
                {
                    State.Status = Lang.T("net.broken");
                }
                Close();
                if (running) Thread.Sleep(1000);
            }
        }
    }
}
