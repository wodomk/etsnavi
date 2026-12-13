// cediag: diagnostyka WinCE pod katem ActiveSync/USB. Zapisuje cediag.txt obok exe:
// wersja systemu, wybrane galezie rejestru (USB function, Comm, Init, ActiveSync), procesy, pliki ActiveSync.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class CeDiag
{
    [DllImport("coredll.dll")] static extern int RegOpenKeyEx(IntPtr h, string sub, int opt, int sam, out IntPtr res);
    [DllImport("coredll.dll")] static extern int RegEnumKeyEx(IntPtr h, int i, StringBuilder name, ref int len, IntPtr r, IntPtr c, IntPtr cl, IntPtr t);
    [DllImport("coredll.dll")] static extern int RegEnumValue(IntPtr h, int i, StringBuilder name, ref int len, IntPtr r, out int type, byte[] data, ref int dlen);
    [DllImport("coredll.dll")] static extern int RegCloseKey(IntPtr h);
    [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
    [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
    [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);

    static readonly IntPtr HKLM = new IntPtr(unchecked((int)0x80000002)), HKCU = new IntPtr(unchecked((int)0x80000001));
    static readonly StringBuilder log = new StringBuilder();

    static void Main()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().GetName().CodeBase);
        log.AppendLine("cediag " + DateTime.Now + "  OS " + Environment.OSVersion);
        string[][] keys = {
            new[] { "HKLM", @"Drivers\USB\FunctionDrivers" },
            new[] { "HKLM", @"Drivers\BuiltIn\UsbFn" },
            new[] { "HKLM", @"Drivers\BuiltIn\USBFN" },
            new[] { "HKLM", @"Drivers\BuiltIn\Serial_Class" },
            new[] { "HKCU", @"ControlPanel\Comm" },
            new[] { "HKLM", @"ControlPanel\Comm" },
            new[] { "HKLM", @"Comm\RasBook" },
            new[] { "HKCU", @"Comm\RasBook" },
            new[] { "HKLM", @"Comm\Rndis" },
            new[] { "HKLM", @"Comm\RNDISFN1" },
            new[] { "HKLM", @"Init" },
            new[] { "HKLM", @"Software\Microsoft\Windows CE Services" },
            new[] { "HKCU", @"Software\Microsoft\Windows CE Services" },
            new[] { "HKLM", @"Software\Microsoft\ActiveSync" },
            new[] { "HKCU", @"Software\Microsoft\ActiveSync" },
            new[] { "HKLM", @"System\StorageManager\Profiles\USBHDProfile" },
            new[] { "HKCU", @"OEM" },
            new[] { "HKLM", @"Software\OEM" },
        };
        foreach (string[] k in keys) Dump(k[0] == "HKLM" ? HKLM : HKCU, k[1], k[0], 0);

        log.AppendLine();
        log.AppendLine("== procesy");
        try { Processes(); } catch (Exception e) { log.AppendLine("blad: " + e.Message); }

        log.AppendLine();
        log.AppendLine("== pliki ActiveSync w \\Windows");
        foreach (string f in new[] { "repllog.exe", "rnaapp.exe", "rapisrv.exe", "udp2tcp.exe", "rapi.dll", "wceusbfn.dll", "serialusbfn.dll", "usbfndrv.dll", "rndisfn.dll", "ppp.dll", "dtpt.dll" })
            log.AppendLine("  " + f + ": " + (File.Exists(@"\Windows\" + f) ? "jest" : "BRAK"));

        string outFile = Path.Combine(dir, "cediag.txt");
        using (var w = new StreamWriter(outFile, false, Encoding.UTF8)) w.Write(log.ToString());
        MessageBox.Show("Zapisano:\n" + outFile, "cediag");
    }

    static void Dump(IntPtr root, string path, string rootName, int depth)
    {
        IntPtr k;
        if (RegOpenKeyEx(root, path, 0, 0, out k) != 0) { if (depth == 0) log.AppendLine("[" + rootName + "\\" + path + "]  (brak)"); return; }
        log.AppendLine("[" + rootName + "\\" + path + "]");
        try
        {
            for (int i = 0; ; i++)
            {
                var name = new StringBuilder(260); int nl = 260, type, dl = 2048; var data = new byte[2048];
                if (RegEnumValue(k, i, name, ref nl, IntPtr.Zero, out type, data, ref dl) != 0) break;
                string v;
                if (type == 4 && dl >= 4) v = "dword:" + BitConverter.ToInt32(data, 0).ToString("X8");
                else if (type == 1 || type == 2 || type == 7) v = "\"" + Encoding.Unicode.GetString(data, 0, Math.Max(0, dl)).TrimEnd('\0').Replace("\0", "|") + "\"";
                else v = "hex(" + type + "):" + BitConverter.ToString(data, 0, Math.Min(dl, 32));
                log.AppendLine("  " + (name.Length == 0 ? "@" : name.ToString()) + " = " + v);
            }
            var subs = new System.Collections.Generic.List<string>();
            for (int i = 0; ; i++)
            {
                var name = new StringBuilder(260); int nl = 260;
                if (RegEnumKeyEx(k, i, name, ref nl, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) break;
                subs.Add(name.ToString());
            }
            if (depth < 4) foreach (string s in subs) Dump(root, path + "\\" + s, rootName, depth + 1);
        }
        finally { RegCloseKey(k); }
    }

    // PROCESSENTRY32 w CE: dwSize(4) cntUsage(4) th32ProcessID(4) th32DefaultHeapID(4) th32ModuleID(4) cntThreads(4)
    // th32ParentProcessID(4) pcPriClassBase(4) dwFlags(4) szExeFile[260 WCHAR] th32MemoryBase(4) th32AccessKey(4)
    static void Processes()
    {
        IntPtr snap = CreateToolhelp32Snapshot(0x2 | 0x40000000, 0);   // TH32CS_SNAPPROCESS | TH32CS_SNAPNOHEAPS
        byte[] pe = new byte[4 * 9 + 520 + 8];
        BitConverter.GetBytes(pe.Length).CopyTo(pe, 0);
        if (Process32First(snap, pe))
            do { log.AppendLine("  " + Encoding.Unicode.GetString(pe, 36, 520).TrimEnd('\0').Split('\0')[0]); }
            while (Process32Next(snap, pe));
        CloseToolhelp32Snapshot(snap);
    }
}
