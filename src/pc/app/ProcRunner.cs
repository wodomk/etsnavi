// Uruchamianie procesow pomocniczych (serwer, wezel agentow, narzedzia) z przechwyceniem wyjscia.
using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

class ProcRunner
{
    readonly string name, exe;
    readonly Func<string> args;
    readonly Action<string, string> log;      // (zrodlo, linia)
    Process proc;
    volatile bool wanted;
    readonly object sync = new object();

    public ProcRunner(string name, string exe, Func<string> args, Action<string, string> log)
    {
        this.name = name; this.exe = exe; this.args = args; this.log = log;
    }

    public bool Running { get { lock (sync) return proc != null && !proc.HasExited; } }
    public bool Wanted { get { return wanted; } }

    public void Start()
    {
        wanted = true;
        lock (sync)
        {
            if (proc != null && !proc.HasExited) return;
            proc = Launch(exe, args(), log, name, OnExit);
        }
    }

    public void Stop()
    {
        wanted = false;
        lock (sync)
        {
            if (proc == null) return;
            KillTree(proc);
            proc = null;
        }
    }

    // zamyka proces razem z potomnymi (serwer uruchamia router Node)
    public static void KillTree(Process p)
    {
        try
        {
            if (p.HasExited) return;
            var k = Process.Start(new ProcessStartInfo("taskkill.exe", "/T /F /PID " + p.Id) { UseShellExecute = false, CreateNoWindow = true });
            k.WaitForExit(5000);
            p.WaitForExit(3000);
        }
        catch { try { p.Kill(); } catch { } }
    }

    int lastCode;

    void OnExit(int code)
    {
        if (!wanted) return;
        // kod 3: port zajety przez inny dzialajacy proces (np. drugi wezel agentow); probujemy co 30 s, bez zasmiecania dziennika
        bool busy = code == 3;
        if (!busy || lastCode != 3) log(name, Lang.F(busy ? "log.port_busy_retry" : "log.restarting", code));
        lastCode = code;
        int delay = busy ? 30000 : 3000;
        ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(delay); if (wanted) { lock (sync) proc = null; Start(); } });
    }

    static readonly Encoding Oem = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);

    public static Process Launch(string exe, string arguments, Action<string, string> log, string name, Action<int> onExit, string workDir = null)
    {
        var psi = new ProcessStartInfo(exe, arguments)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            WorkingDirectory = workDir ?? Paths.Bin,
        };
        // nasze programy pisza w UTF-8 (cyrylica, polskie znaki), reszta (PowerShell, winget, npm) w kodowaniu konsoli
        bool ours = exe.StartsWith(Paths.Bin, StringComparison.OrdinalIgnoreCase) || exe.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase);
        psi.StandardOutputEncoding = psi.StandardErrorEncoding = ours ? new UTF8Encoding(false) : Oem;
        psi.EnvironmentVariables["ETSNAVI_LANG"] = Lang.Code;
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (s, e) => { if (e.Data != null) log(name, e.Data); };
        p.ErrorDataReceived += (s, e) => { if (e.Data != null) log(name, e.Data); };
        if (onExit != null) p.Exited += (s, e) => { int c = -1; try { c = p.ExitCode; } catch { } onExit(c); };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return p;
    }

    // uruchamia narzedzie i czeka na wynik; zwraca kod wyjscia
    public static int Run(string exe, string arguments, Action<string, string> log, string name, int timeoutMs = 600000)
    {
        return RunIn(null, exe, arguments, log, name, timeoutMs);
    }

    public static int RunIn(string workDir, string exe, string arguments, Action<string, string> log, string name, int timeoutMs = 600000)
    {
        try
        {
            Process p = Launch(exe, arguments, log, name, null, workDir);
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } log(name, "przekroczony czas"); return -1; }
            p.WaitForExit();
            return p.ExitCode;
        }
        catch (Exception e) { log(name, "nie mozna uruchomic: " + e.Message); return -1; }
    }

    // polecenie wymagajace uprawnien administratora (okno UAC)
    public static bool RunElevated(string exe, string arguments)
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo(exe, arguments) { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch { return false; }   // anulowane okno UAC
    }
}
