// cemon: przez 90 s zapisuje zmiany listy procesow (co 200 ms) i stanu polaczenia do cemon.txt obok exe.
// Uruchom, potem podlacz kabel USB w trybie ActiveSync. Na koniec okienko "Zapisano".
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class CeMon
{
    [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
    [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);

    static void Main()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().GetName().CodeBase);
        var log = new StringBuilder();
        log.AppendLine("cemon start " + DateTime.Now);
        var form = new Form();
        form.Text = "cemon"; form.WindowState = FormWindowState.Maximized;
        var lbl = new Label(); lbl.Dock = DockStyle.Fill; lbl.Font = new System.Drawing.Font("Tahoma", 14, System.Drawing.FontStyle.Bold);
        lbl.Text = "cemon: nagrywam 90 s\nPodlacz teraz kabel USB (ActiveSync)"; form.Controls.Add(lbl);
        form.Show(); Application.DoEvents();

        var prev = new Dictionary<string, bool>();
        int start = Environment.TickCount;
        while (Environment.TickCount - start < 90000)
        {
            var now = Snapshot();
            int t = Environment.TickCount - start;
            foreach (string p in now.Keys) if (!prev.ContainsKey(p)) log.AppendLine(string.Format("{0,6} ms  + {1}", t, p));
            foreach (string p in prev.Keys) if (!now.ContainsKey(p)) log.AppendLine(string.Format("{0,6} ms  - {1}", t, p));
            prev = now;
            lbl.Text = "cemon: nagrywam " + (90 - t / 1000) + " s\nPodlacz teraz kabel USB (ActiveSync)\n\n" + string.Join(", ", new List<string>(now.Keys).ToArray());
            Application.DoEvents();
            Thread.Sleep(200);
        }
        string outFile = Path.Combine(dir, "cemon_" + DateTime.Now.ToString("HHmmss") + ".txt");   // kazde uruchomienie osobno
        using (var w = new StreamWriter(outFile, false, Encoding.UTF8)) w.Write(log.ToString());
        MessageBox.Show("Zapisano:\n" + outFile, "cemon");
    }

    // nazwy procesow z licznikiem (kilka udevice.exe)
    static Dictionary<string, bool> Snapshot()
    {
        var r = new Dictionary<string, bool>();
        IntPtr snap = CreateToolhelp32Snapshot(0x2 | 0x40000000, 0);
        byte[] pe = new byte[4 * 9 + 520 + 8];
        BitConverter.GetBytes(pe.Length).CopyTo(pe, 0);
        if (Process32First(snap, pe))
            do
            {
                string n = Encoding.Unicode.GetString(pe, 36, 520).Split('\0')[0];
                int pid = BitConverter.ToInt32(pe, 8);
                r[n + " #" + pid.ToString("X")] = true;
            } while (Process32Next(snap, pe));
        CloseToolhelp32Snapshot(snap);
        return r;
    }
}

