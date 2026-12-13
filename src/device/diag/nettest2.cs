// nettest2: przez 60 s probuje polaczyc sie z PC (ppp_peer, 192.168.55.100, 169.254.2.2) na porcie 5555.
// Wynik w nettest2.txt obok exe. Uruchom, potem podlacz kabel w trybie ActiveSync.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class NetTest2
{
    static void Main()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().GetName().CodeBase);
        var log = new StringBuilder();
        var form = new Form(); form.Text = "nettest2"; form.WindowState = FormWindowState.Maximized;
        var lbl = new Label(); lbl.Dock = DockStyle.Fill; lbl.Font = new System.Drawing.Font("Tahoma", 12, System.Drawing.FontStyle.Bold);
        form.Controls.Add(lbl); form.Show();
        int start = Environment.TickCount, ok = 0;
        string[] targets = { "ppp_peer", "192.168.55.100", "169.254.2.2" };
        while (Environment.TickCount - start < 60000 && ok < 3)
        {
            int t = (Environment.TickCount - start) / 1000;
            try { foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList) log.AppendLine(t + " s  moje ip: " + ip); } catch { }
            foreach (string target in targets)
            {
                try
                {
                    var c = new TcpClient();
                    c.Connect(target, 5555);
                    byte[] hello = Encoding.ASCII.GetBytes("HELLO-LARK " + target + "\n");
                    NetworkStream s = c.GetStream();
                    s.Write(hello, 0, hello.Length);
                    byte[] buf = new byte[128];
                    int n = s.Read(buf, 0, buf.Length);
                    log.AppendLine(t + " s  OK " + target + " -> " + Encoding.ASCII.GetString(buf, 0, n).Trim());
                    c.Close();
                    ok++;
                }
                catch (Exception e) { log.AppendLine(t + " s  FAIL " + target + ": " + e.GetType().Name + " " + (e is SocketException ? ((SocketException)e).ErrorCode.ToString() : "")); }
            }
            lbl.Text = "nettest2: " + (60 - t) + " s\nPodlacz kabel w trybie ActiveSync\nudane polaczenia: " + ok;
            Application.DoEvents();
            Thread.Sleep(2000);
        }
        string outFile = Path.Combine(dir, "nettest2_" + DateTime.Now.ToString("HHmmss") + ".txt");
        using (var w = new StreamWriter(outFile, false, Encoding.UTF8)) w.Write(log.ToString());
        MessageBox.Show("Udane: " + ok + "\nZapisano: " + outFile, "nettest2");
    }
}

