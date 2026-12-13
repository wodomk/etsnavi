// Test łącza WinCE -> PC przez ActiveSync. Wynik zapisuje do nettest.txt obok exe.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

static class NetTest
{
    static void Main()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().GetName().CodeBase);
        var log = new StringBuilder();
        log.AppendLine("start " + DateTime.Now);
        try
        {
            string host = Dns.GetHostName();
            log.AppendLine("hostname: " + host);
            foreach (IPAddress ip in Dns.GetHostEntry(host).AddressList) log.AppendLine("  ip: " + ip);
        }
        catch (Exception e) { log.AppendLine("dns local: " + e.Message); }

        foreach (string target in new string[] { "ppp_peer", "169.254.2.2", "192.168.55.100" })
        {
            try
            {
                var c = new TcpClient();
                c.Connect(target, 5555);
                NetworkStream s = c.GetStream();
                byte[] hello = Encoding.ASCII.GetBytes("HELLO " + target + "\n");
                s.Write(hello, 0, hello.Length);
                byte[] buf = new byte[256];
                int n = s.Read(buf, 0, buf.Length);
                log.AppendLine("OK " + target + " -> " + Encoding.ASCII.GetString(buf, 0, n).Trim());
                c.Close();
            }
            catch (Exception e) { log.AppendLine("FAIL " + target + ": " + e.Message); }
        }
        using (var w = new StreamWriter(Path.Combine(dir, "nettest.txt"))) w.Write(log.ToString());
    }
}
