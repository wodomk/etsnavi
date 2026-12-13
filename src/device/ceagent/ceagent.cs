// ceagent: zamiennik RAPI dla nawigacji WinCE (np. Lark z niedzialajacym rapisrv).
// Dziala w tle, laczy sie z PC (ppp_peer:47100 przez ActiveSync) i wykonuje polecenia z tools/ce (ce.exe).
// Przy pierwszym uruchomieniu dopisuje sie do autostartu (HKLM\Init).
//
// Ramki (UTF-8):  PC -> nawigacja:  "REQ <id> <op> <bajty_argumentow> <bajty_danych>\n" + argumenty (rozdzielone \t) + dane
//                 nawigacja -> PC:  "RES <id> <ok 1/0> <bajty_danych>\n" + dane
//                 po polaczeniu:   "HELLO <nazwa> <sciezka_exe>\n"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class CeAgent
{
    const int Port = 47100;
    static string exePath;

    [DllImport("coredll.dll", SetLastError = true)] static extern IntPtr CreateMutex(IntPtr a, bool own, string name);
    [DllImport("coredll.dll")] static extern int RegCreateKeyEx(IntPtr h, string sub, int r, string cls, int opt, int sam, IntPtr sec, out IntPtr res, out int disp);
    [DllImport("coredll.dll")] static extern int RegOpenKeyEx(IntPtr h, string sub, int opt, int sam, out IntPtr res);
    [DllImport("coredll.dll")] static extern int RegSetValueEx(IntPtr h, string name, int r, int type, byte[] data, int len);
    [DllImport("coredll.dll")] static extern int RegQueryValueEx(IntPtr h, string name, IntPtr r, out int type, byte[] data, ref int len);
    [DllImport("coredll.dll")] static extern int RegEnumKeyEx(IntPtr h, int i, StringBuilder name, ref int len, IntPtr r, IntPtr c, IntPtr cl, IntPtr t);
    [DllImport("coredll.dll")] static extern int RegEnumValue(IntPtr h, int i, StringBuilder name, ref int len, IntPtr r, out int type, byte[] data, ref int dlen);
    [DllImport("coredll.dll")] static extern int RegDeleteValue(IntPtr h, string name);
    [DllImport("coredll.dll")] static extern int RegFlushKey(IntPtr h);
    [DllImport("coredll.dll")] static extern int RegCloseKey(IntPtr h);
    [DllImport("coredll.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("coredll.dll")] static extern bool TerminateProcess(IntPtr h, int code);
    [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("coredll.dll")] static extern bool KernelIoControl(int code, IntPtr inb, int inl, IntPtr outb, int outl, IntPtr ret);
    [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
    [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);

    static readonly IntPtr HKLM = new IntPtr(unchecked((int)0x80000002)), HKCU = new IntPtr(unchecked((int)0x80000001));

    static void Main(string[] args)
    {
        // --takeover: nowa wersja startuje obok starej (do podmiany ceagent.exe), bez blokady i bez autostartu
        bool takeover = args.Length > 0 && args[0] == "--takeover";
        CreateMutex(IntPtr.Zero, true, "etsnavi-ceagent");
        if (Marshal.GetLastWin32Error() == 183 && !takeover) return;   // juz dziala
        exePath = Assembly.GetExecutingAssembly().GetName().CodeBase;
        if (!takeover) try { InstallAutostart(); } catch { }
        while (!quit)
        {
            try { Serve(); } catch { }
            if (!quit) Thread.Sleep(3000);
        }
    }

    static bool quit;

    // autostart przy starcie systemu: HKLM\Init\Launch97 = ta sciezka, zalezny od device(20) i gwes(30)
    static void InstallAutostart()
    {
        IntPtr k; int disp;
        if (RegCreateKeyEx(HKLM, "Init", 0, null, 0, 0, IntPtr.Zero, out k, out disp) != 0) return;
        byte[] cur = new byte[1024]; int type, len = cur.Length;
        string existing = RegQueryValueEx(k, "Launch97", IntPtr.Zero, out type, cur, ref len) == 0
            ? Encoding.Unicode.GetString(cur, 0, len).TrimEnd('\0') : "";
        if (!string.Equals(existing, exePath, StringComparison.OrdinalIgnoreCase))
        {
            byte[] v = Encoding.Unicode.GetBytes(exePath + "\0");
            RegSetValueEx(k, "Launch97", 0, 1, v, v.Length);
            byte[] dep = { 0x14, 0x00, 0x1E, 0x00 };
            RegSetValueEx(k, "Depend97", 0, 3, dep, dep.Length);
            RegFlushKey(k);
        }
        RegCloseKey(k);
    }

    static void Serve()
    {
        var c = new TcpClient();
        c.Connect("ppp_peer", Port);
        NetworkStream s = c.GetStream();
        try
        {
            Write(s, Encoding.UTF8.GetBytes("HELLO " + System.Net.Dns.GetHostName() + " " + exePath.Replace(' ', '?') + "\n"));
            while (true)
            {
                string head = ReadLine(s);
                if (head == null) break;
                string[] h = head.Split(' ');
                if (h.Length < 5 || h[0] != "REQ") continue;
                string id = h[1], op = h[2];
                byte[] argb = ReadExact(s, int.Parse(h[3]));
                byte[] data = ReadExact(s, int.Parse(h[4]));
                string[] a = argb.Length == 0 ? new string[0] : Encoding.UTF8.GetString(argb, 0, argb.Length).Split('\t');
                byte[] res; bool ok = true;
                try { res = Handle(op, a, data); }
                catch (Exception e) { ok = false; res = Encoding.UTF8.GetBytes(e.GetType().Name + ": " + e.Message); }
                Write(s, Encoding.UTF8.GetBytes("RES " + id + " " + (ok ? "1" : "0") + " " + res.Length + "\n"));
                Write(s, res);
                if (op == "quit") { quit = true; return; }
            }
        }
        finally { c.Close(); }
    }

    static byte[] T(string s) { return Encoding.UTF8.GetBytes(s); }

    static byte[] Handle(string op, string[] a, byte[] data)
    {
        switch (op)
        {
            case "ping": return T("pong");
            case "info":
                return T("OS " + Environment.OSVersion + "\nCLR " + Environment.Version + "\nagent " + exePath +
                         "\nczas " + DateTime.Now + "\nwolna pamiec (GC) " + GC.GetTotalMemory(false));
            case "ls":
            {
                var sb = new StringBuilder();
                string dir = a[0], pat = a.Length > 1 ? a[1] : "*";
                foreach (string d in Directory.GetDirectories(dir)) sb.AppendLine("     <DIR>  " + Path.GetFileName(d));
                foreach (string f in Directory.GetFiles(dir, pat)) sb.AppendLine(string.Format("{0,10}  {1}  {2}", new FileInfo(f).Length, File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm"), Path.GetFileName(f)));
                return T(sb.ToString());
            }
            case "pull":
                using (var fs = new FileStream(a[0], FileMode.Open, FileAccess.Read)) { var b = new byte[fs.Length]; int g = 0; while (g < b.Length) { int n = fs.Read(b, g, b.Length - g); if (n <= 0) break; g += n; } return b; }
            case "push":
            {
                string dir = Path.GetDirectoryName(a[0]);
                if (dir != null && dir.Length > 0 && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = a[0] + ".part";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write)) fs.Write(data, 0, data.Length);
                if (File.Exists(a[0])) File.Delete(a[0]);
                File.Move(tmp, a[0]);
                return T("zapisano " + data.Length + " B");
            }
            case "mkdir": Directory.CreateDirectory(a[0]); return T("ok");
            case "rm":
                if (Directory.Exists(a[0])) Directory.Delete(a[0], a.Length > 1 && a[1] == "-r"); else File.Delete(a[0]);
                return T("usunieto");
            case "mv": File.Move(a[0], a[1]); return T("ok");
            case "run":
            {
                Process p = Process.Start(a[0], a.Length > 1 ? string.Join(" ", a, 1, a.Length - 1) : "");
                return T("uruchomiono pid " + (p == null ? "?" : p.Id.ToString("X")));
            }
            case "ps": return T(Processes(null));
            case "kill": return T(Processes(a[0]));
            case "reg": return T(RegDump(a[0], a.Length > 1 ? int.Parse(a[1]) : 3));
            case "regset": return T(RegSet(a[0], a[1], a[2], a[3]));
            case "regdel": return T(RegDel(a[0], a[1]));
            case "reboot":
                new Thread(delegate() { Thread.Sleep(500); KernelIoControl(0x101003C, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero); }).Start();
                return T("restart...");
            case "quit": return T("koniec agenta");
        }
        throw new ArgumentException("nieznane polecenie " + op);
    }

    // lista procesow; z argumentem: zabija procesy o tej nazwie albo pid (hex)
    static string Processes(string kill)
    {
        var sb = new StringBuilder();
        IntPtr snap = CreateToolhelp32Snapshot(0x2 | 0x40000000, 0);
        byte[] pe = new byte[4 * 9 + 520 + 8];
        BitConverter.GetBytes(pe.Length).CopyTo(pe, 0);
        if (Process32First(snap, pe))
            do
            {
                string n = Encoding.Unicode.GetString(pe, 36, 520).Split('\0')[0];
                int pid = BitConverter.ToInt32(pe, 8);
                if (kill == null) sb.AppendLine(pid.ToString("X8") + "  " + n);
                else if (string.Equals(n, kill, StringComparison.OrdinalIgnoreCase) || pid.ToString("X") == kill.ToUpper().TrimStart('0'))
                {
                    IntPtr h = OpenProcess(1, false, pid);
                    bool ok = h != IntPtr.Zero && TerminateProcess(h, 1);
                    if (h != IntPtr.Zero) CloseHandle(h);
                    sb.AppendLine((ok ? "zabito " : "nie udalo sie zabic ") + n + " " + pid.ToString("X"));
                }
            } while (Process32Next(snap, pe));
        CloseToolhelp32Snapshot(snap);
        return sb.Length == 0 && kill != null ? "nie znaleziono " + kill : sb.ToString();
    }

    static IntPtr Root(ref string path)
    {
        IntPtr r = path.StartsWith("HKCU") ? HKCU : HKLM;
        int i = path.IndexOf('\\');
        path = i < 0 ? "" : path.Substring(i + 1);
        return r;
    }

    static string RegDump(string path, int depth)
    {
        var sb = new StringBuilder();
        string sub = path;
        IntPtr root = Root(ref sub);
        Dump(root, sub, path.Substring(0, 4), depth, sb);
        return sb.ToString();
    }

    static void Dump(IntPtr root, string path, string rootName, int depth, StringBuilder log)
    {
        IntPtr k;
        if (RegOpenKeyEx(root, path, 0, 0, out k) != 0) { log.AppendLine("[" + rootName + "\\" + path + "]  (brak)"); return; }
        log.AppendLine("[" + rootName + "\\" + path + "]");
        try
        {
            for (int i = 0; ; i++)
            {
                var name = new StringBuilder(260); int nl = 260, type, dl = 4096; var data = new byte[4096];
                if (RegEnumValue(k, i, name, ref nl, IntPtr.Zero, out type, data, ref dl) != 0) break;
                string v;
                if (type == 4 && dl >= 4) v = "dword:" + BitConverter.ToInt32(data, 0).ToString("X8");
                else if (type == 1 || type == 2 || type == 7) v = "\"" + Encoding.Unicode.GetString(data, 0, Math.Max(0, dl)).TrimEnd('\0').Replace("\0", "|") + "\"";
                else v = "hex(" + type + "):" + BitConverter.ToString(data, 0, Math.Min(dl, 64));
                log.AppendLine("  " + (name.Length == 0 ? "@" : name.ToString()) + " = " + v);
            }
            var subs = new List<string>();
            for (int i = 0; ; i++)
            {
                var name = new StringBuilder(260); int nl = 260;
                if (RegEnumKeyEx(k, i, name, ref nl, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) break;
                subs.Add(name.ToString());
            }
            if (depth > 0) foreach (string s in subs) Dump(root, path.Length == 0 ? s : path + "\\" + s, rootName, depth - 1, log);
            else foreach (string s in subs) log.AppendLine("  [" + s + "]");
        }
        finally { RegCloseKey(k); }
    }

    // regset <klucz> <nazwa> <sz|dword> <wartosc>
    static string RegSet(string path, string name, string type, string value)
    {
        string sub = path;
        IntPtr root = Root(ref sub);
        IntPtr k; int disp;
        if (RegCreateKeyEx(root, sub, 0, null, 0, 0, IntPtr.Zero, out k, out disp) != 0) return "nie mozna otworzyc " + path;
        int rc;
        if (type == "dword") { byte[] b = BitConverter.GetBytes(Convert.ToInt32(value, value.StartsWith("0x") ? 16 : 10)); rc = RegSetValueEx(k, name, 0, 4, b, 4); }
        else { byte[] b = Encoding.Unicode.GetBytes(value + "\0"); rc = RegSetValueEx(k, name, 0, 1, b, b.Length); }
        RegFlushKey(k);
        RegCloseKey(k);
        return rc == 0 ? "zapisano" : "blad " + rc;
    }

    static string RegDel(string path, string name)
    {
        string sub = path;
        IntPtr root = Root(ref sub);
        IntPtr k;
        if (RegOpenKeyEx(root, sub, 0, 0, out k) != 0) return "brak klucza";
        int rc = RegDeleteValue(k, name);
        RegFlushKey(k);
        RegCloseKey(k);
        return rc == 0 ? "usunieto" : "blad " + rc;
    }

    // ---- ramki ----
    static void Write(NetworkStream s, byte[] b) { if (b.Length > 0) s.Write(b, 0, b.Length); }

    static string ReadLine(NetworkStream s)
    {
        var ms = new MemoryStream();
        while (true)
        {
            int b = s.ReadByte();
            if (b < 0) return null;
            if (b == '\n') break;
            ms.WriteByte((byte)b);
        }
        return Encoding.UTF8.GetString(ms.ToArray(), 0, (int)ms.Length);
    }

    static byte[] ReadExact(NetworkStream s, int n)
    {
        var b = new byte[n];
        int g = 0;
        while (g < n) { int r = s.Read(b, g, n - g); if (r <= 0) throw new IOException("koniec polaczenia"); g += r; }
        return b;
    }
}
