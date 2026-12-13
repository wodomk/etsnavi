# Test połączenia RAPI z urządzeniem WinCE przez WMDC.
# Uruchom: powershell -ExecutionPolicy Bypass -File rapi_probe.ps1
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class Rapi {
    [StructLayout(LayoutKind.Sequential)]
    public struct RAPIINIT { public int cbSize; public IntPtr heRapiInit; public int hrRapiInit; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CEOSVERSIONINFO {
        public int dwOSVersionInfoSize, dwMajorVersion, dwMinorVersion, dwBuildNumber, dwPlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szCSDVersion;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    public struct CE_FIND_DATA {
        public int dwFileAttributes;
        public long ftCreationTime, ftLastAccessTime, ftLastWriteTime;
        public int nFileSizeHigh, nFileSizeLow, dwOID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
    }

    [DllImport("rapi.dll")] public static extern int CeRapiInitEx(ref RAPIINIT p);
    [DllImport("rapi.dll")] public static extern int CeRapiUninit();
    [DllImport("rapi.dll")] public static extern bool CeGetVersionEx(ref CEOSVERSIONINFO v);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CeFindFirstFile(string name, out CE_FIND_DATA d);
    [DllImport("rapi.dll", CharSet = CharSet.Unicode)] public static extern bool CeFindNextFile(IntPtr h, out CE_FIND_DATA d);
    [DllImport("rapi.dll")] public static extern bool CeFindClose(IntPtr h);
    [DllImport("rapi.dll")] public static extern int CeGetSystemMetrics(int i);
    [DllImport("rapi.dll")] public static extern int CeGetLastError();
    [DllImport("rapi.dll")] public static extern int CeRapiGetError();
    [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);

    public static string Probe(string pattern) {
        var sb = new StringBuilder();
        var init = new RAPIINIT(); init.cbSize = Marshal.SizeOf(init);
        int hr = CeRapiInitEx(ref init);
        if (hr != 0) return "CeRapiInitEx hr=0x" + hr.ToString("X8");
        uint w = WaitForSingleObject(init.heRapiInit, 15000);
        if (w != 0) { CeRapiUninit(); return "BRAK POLACZENIA RAPI (timeout 15 s)"; }
        if (init.hrRapiInit != 0) { CeRapiUninit(); return "RAPI init hr=0x" + init.hrRapiInit.ToString("X8"); }

        var v = new CEOSVERSIONINFO(); v.dwOSVersionInfoSize = Marshal.SizeOf(v);
        sb.AppendLine("Proces: " + (IntPtr.Size * 8) + "-bit");
        if (CeGetVersionEx(ref v))
            sb.AppendLine(string.Format("WinCE {0}.{1} build {2} {3}", v.dwMajorVersion, v.dwMinorVersion, v.dwBuildNumber, v.szCSDVersion));
        else
            sb.AppendLine(string.Format("CeGetVersionEx blad: CeGetLastError={0} CeRapiGetError=0x{1:X8}", CeGetLastError(), CeRapiGetError()));
        sb.AppendLine(string.Format("Ekran: {0}x{1}", CeGetSystemMetrics(0), CeGetSystemMetrics(1)));

        CE_FIND_DATA d;
        IntPtr h = CeFindFirstFile(pattern, out d);
        if (h != new IntPtr(-1)) {
            do { sb.AppendLine("  " + d.cFileName + "  " + d.nFileSizeLow); } while (CeFindNextFile(h, out d));
            CeFindClose(h);
        } else sb.AppendLine("Brak plikow dla " + pattern);
        CeRapiUninit();
        return sb.ToString();
    }
}
'@
$pattern = if ($args.Count) { $args[0] } else { '\*' }
[Rapi]::Probe($pattern)
