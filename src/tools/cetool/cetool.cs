// cetool: obsługa urządzenia WinCE przez RAPI (WMDC/ActiveSync).
//   cetool info
//   cetool ls   <wzorzec CE>          np. "\SDMMC\*"
//   cetool push <plik PC> <ścieżka CE>
//   cetool pull <ścieżka CE> <plik PC>
//   cetool mkdir <katalog CE>
//   cetool rm   <plik CE>
//   cetool run  <exe CE> [argumenty]
using System;
using System.IO;
using System.Runtime.InteropServices;

static class Rapi
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RAPIINIT { public int cbSize; public IntPtr heRapiInit; public int hrRapiInit; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CEOSVERSIONINFO
    {
        public int dwOSVersionInfoSize, dwMajorVersion, dwMinorVersion, dwBuildNumber, dwPlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szCSDVersion;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    public struct CE_FIND_DATA
    {
        public int dwFileAttributes;
        public long ftCreationTime, ftLastAccessTime, ftLastWriteTime;
        public int nFileSizeHigh, nFileSizeLow, dwOID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("rapi.dll")] public static extern int CeRapiInitEx(ref RAPIINIT p);
    [DllImport("rapi.dll")] public static extern int CeRapiUninit();
    [DllImport("rapi.dll")] public static extern int CeGetLastError();
    [DllImport("rapi.dll")] public static extern bool CeGetVersionEx(ref CEOSVERSIONINFO v);
    [DllImport("rapi.dll")] public static extern int CeGetSystemMetrics(int i);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CeFindFirstFile(string name, out CE_FIND_DATA d);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern bool CeFindNextFile(IntPtr h, out CE_FIND_DATA d);
    [DllImport("rapi.dll")] public static extern bool CeFindClose(IntPtr h);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CeCreateFile(string name, uint access, int share, IntPtr sec, int disp, int flags, IntPtr tmpl);
    [DllImport("rapi.dll")] public static extern bool CeReadFile(IntPtr h, byte[] buf, int n, out int read, IntPtr ov);
    [DllImport("rapi.dll")] public static extern bool CeWriteFile(IntPtr h, byte[] buf, int n, out int written, IntPtr ov);
    [DllImport("rapi.dll")] public static extern bool CeCloseHandle(IntPtr h);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern bool CeCreateDirectory(string name, IntPtr sec);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern bool CeDeleteFile(string name);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)]
    public static extern bool CeCreateProcess(string app, string cmd, IntPtr a, IntPtr b, bool inh, int flags, IntPtr env, IntPtr dir, IntPtr si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern int CeRegOpenKeyEx(IntPtr hKey, string sub, int opt, int sam, out IntPtr res);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern int CeRegEnumKeyEx(IntPtr hKey, int i, System.Text.StringBuilder name, ref int len, IntPtr r, IntPtr c, IntPtr cl, IntPtr t);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern int CeRegEnumValue(IntPtr hKey, int i, System.Text.StringBuilder name, ref int len, IntPtr r, out int type, byte[] data, ref int dlen);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern int CeRegSetValueEx(IntPtr hKey, string name, int r, int type, byte[] data, int len);
    [DllImport("rapi.dll")] public static extern int CeRegCloseKey(IntPtr hKey);
    public static readonly IntPtr HKLM = new IntPtr(unchecked((int)0x80000002)), HKCU = new IntPtr(unchecked((int)0x80000001));

    public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
    public const int CREATE_ALWAYS = 2, OPEN_EXISTING = 3, FILE_ATTRIBUTE_NORMAL = 0x80, FILE_ATTRIBUTE_DIRECTORY = 0x10;
    public static readonly IntPtr INVALID = new IntPtr(-1);
}

static class Program
{
    static int Fail(string msg) { Console.Error.WriteLine("BLAD: " + msg); return 1; }
    [DllImport("rapi.dll")] static extern int CeRapiGetError();

    static int Main(string[] a)
    {
        if (a.Length == 0) { Console.WriteLine("cetool info|ls|push|pull|mkdir|rm|run ..."); return 2; }

        var init = new Rapi.RAPIINIT(); init.cbSize = Marshal.SizeOf(init);
        if (Rapi.CeRapiInitEx(ref init) != 0) return Fail("CeRapiInitEx");
        if (Rapi.WaitForSingleObject(init.heRapiInit, 15000) != 0 || init.hrRapiInit != 0)
        {
            Rapi.CeRapiUninit();
            return Fail("brak polaczenia z urzadzeniem (WMDC)");
        }
        try { return Run(a); }
        finally { Rapi.CeRapiUninit(); }
    }

    static int Run(string[] a)
    {
        switch (a[0].ToLowerInvariant())
        {
            case "info":
            {
                var v = new Rapi.CEOSVERSIONINFO(); v.dwOSVersionInfoSize = Marshal.SizeOf(v);
                Rapi.CeGetVersionEx(ref v);
                Console.WriteLine("WinCE {0}.{1}  ekran {2}x{3}", v.dwMajorVersion, v.dwMinorVersion,
                    Rapi.CeGetSystemMetrics(0), Rapi.CeGetSystemMetrics(1));
                return 0;
            }
            case "ls":
            {
                Rapi.CE_FIND_DATA d;
                IntPtr h = Rapi.CeFindFirstFile(a.Length > 1 ? a[1] : "\\*", out d);
                if (h == Rapi.INVALID) return Fail("nic nie znaleziono (CeGetLastError=" + Rapi.CeGetLastError() + ", CeRapiGetError=0x" + CeRapiGetError().ToString("X8") + ")");
                do
                {
                    bool dir = (d.dwFileAttributes & Rapi.FILE_ATTRIBUTE_DIRECTORY) != 0;
                    Console.WriteLine("{0,10}  {1}", dir ? "<DIR>" : d.nFileSizeLow.ToString(), d.cFileName);
                } while (Rapi.CeFindNextFile(h, out d));
                Rapi.CeFindClose(h);
                return 0;
            }
            case "push":
            {
                byte[] data = File.ReadAllBytes(a[1]);
                IntPtr h = Rapi.CeCreateFile(a[2], Rapi.GENERIC_WRITE, 0, IntPtr.Zero, Rapi.CREATE_ALWAYS, Rapi.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
                if (h == Rapi.INVALID) return Fail("nie mozna utworzyc " + a[2] + " (err " + Rapi.CeGetLastError() + ", plik w uzyciu?)");
                int off = 0;
                while (off < data.Length)
                {
                    int n = Math.Min(65536, data.Length - off), w;
                    byte[] chunk = new byte[n];
                    Buffer.BlockCopy(data, off, chunk, 0, n);
                    if (!Rapi.CeWriteFile(h, chunk, n, out w, IntPtr.Zero)) { Rapi.CeCloseHandle(h); return Fail("zapis"); }
                    off += w;
                }
                Rapi.CeCloseHandle(h);
                Console.WriteLine("wgrano {0} B -> {1}", data.Length, a[2]);
                return 0;
            }
            case "pull":
            {
                IntPtr h = Rapi.CeCreateFile(a[1], Rapi.GENERIC_READ, 1, IntPtr.Zero, Rapi.OPEN_EXISTING, 0, IntPtr.Zero);
                if (h == Rapi.INVALID) return Fail("nie mozna otworzyc " + a[1]);
                using (var fs = File.Create(a[2]))
                {
                    byte[] buf = new byte[65536]; int r;
                    while (Rapi.CeReadFile(h, buf, buf.Length, out r, IntPtr.Zero) && r > 0) fs.Write(buf, 0, r);
                }
                Rapi.CeCloseHandle(h);
                Console.WriteLine("pobrano {0} -> {1}", a[1], a[2]);
                return 0;
            }
            case "mkdir":
                Rapi.CeCreateDirectory(a[1], IntPtr.Zero);
                return 0;
            case "rm":
                return Rapi.CeDeleteFile(a[1]) ? 0 : Fail("nie usunieto " + a[1]);
            case "run":
            {
                string args = a.Length > 2 ? string.Join(" ", a, 2, a.Length - 2) : "";
                Rapi.PROCESS_INFORMATION pi;
                if (!Rapi.CeCreateProcess(a[1], args, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out pi))
                    return Fail("nie uruchomiono " + a[1] + " (err " + Rapi.CeGetLastError() + ")");
                Rapi.CeCloseHandle(pi.hProcess); Rapi.CeCloseHandle(pi.hThread);
                Console.WriteLine("uruchomiono {0} (pid {1})", a[1], pi.dwProcessId);
                return 0;
            }
            case "regfind":     // cetool regfind <tekst>  - szuka w rejestrze wartosci tekstowych zawierajacych tekst
                foreach (var root in new[] { new { h = Rapi.HKLM, n = "HKLM" }, new { h = Rapi.HKCU, n = "HKCU" } })
                    RegFind(root.h, "", root.n, a[1].ToLowerInvariant(), 0);
                return 0;
            case "regset":      // cetool regset HKLM\klucz nazwa tekst
            {
                string full = a[1];
                IntPtr root = full.StartsWith("HKCU") ? Rapi.HKCU : Rapi.HKLM;
                string sub = full.Substring(full.IndexOf('\\') + 1);
                IntPtr k;
                if (Rapi.CeRegOpenKeyEx(root, sub, 0, 0, out k) != 0) return Fail("brak klucza " + full);
                byte[] data = System.Text.Encoding.Unicode.GetBytes(a[3] + "\0");
                int rc = Rapi.CeRegSetValueEx(k, a[2], 0, 1, data, data.Length);
                Rapi.CeRegCloseKey(k);
                return rc == 0 ? 0 : Fail("zapis rc=" + rc);
            }
        }
        return Fail("nieznane polecenie " + a[0]);
    }

    static void RegFind(IntPtr root, string path, string rootName, string needle, int depth)
    {
        if (depth > 8) return;
        IntPtr k;
        if (Rapi.CeRegOpenKeyEx(root, path, 0, 0, out k) != 0) return;
        try
        {
            for (int i = 0; ; i++)
            {
                var name = new System.Text.StringBuilder(260); int nl = 260, type, dl = 4096;
                var data = new byte[4096];
                if (Rapi.CeRegEnumValue(k, i, name, ref nl, IntPtr.Zero, out type, data, ref dl) != 0) break;
                if (type == 1 || type == 2 || type == 7)
                {
                    string s = System.Text.Encoding.Unicode.GetString(data, 0, Math.Max(0, dl)).Replace("\0", " | ").Trim();
                    if (s.ToLowerInvariant().Contains(needle) || name.ToString().ToLowerInvariant().Contains(needle))
                        Console.WriteLine(rootName + "\\" + path + "  [" + name + "] = " + s);
                }
            }
            var subs = new System.Collections.Generic.List<string>();
            for (int i = 0; ; i++)
            {
                var name = new System.Text.StringBuilder(260); int nl = 260;
                if (Rapi.CeRegEnumKeyEx(k, i, name, ref nl, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) break;
                subs.Add(name.ToString());
            }
            foreach (string s in subs) RegFind(root, path.Length == 0 ? s : path + "\\" + s, rootName, needle, depth + 1);
        }
        finally { Rapi.CeRegCloseKey(k); }
    }
}
