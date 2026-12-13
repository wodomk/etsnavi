// Kreator instalacji: sprawdza kazdy wymagany element, mowi skad go wziac, robi co sie da sam, na koniec tworzy skroty.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class SetupWizard : Form
{
    public enum State { Ok, Missing, Optional }
    public class Result { public State State; public string Detail; public Result(State s, string d) { State = s; Detail = d; } }
    public class Act { public string Label; public BtnKind Kind; public Action<SetupWizard> Run; }
    public class Step
    {
        public string Title, Why;
        public bool Required = true;
        public Func<Result> Check;
        public Func<List<Act>> Actions = () => new List<Act>();
    }

    static Act A(string label, BtnKind kind, Action<SetupWizard> run) { return new Act { Label = label, Kind = kind, Run = run }; }

    // ================= kroki =================
    public static List<Step> Steps()
    {
        var l = new List<Step>();

        // jezyk programu i nawigacji (pierwszy krok, przyciski z nazwami jezykow)
        l.Add(new Step
        {
            Title = Lang.T("wiz.lang.title"),
            Why = Lang.T("wiz.lang.why"),
            Check = () => new Result(State.Ok, Lang.F("wiz.lang.ok", Lang.Names[Math.Max(0, Array.IndexOf(Lang.Codes, Lang.Code))])),
            Actions = () =>
            {
                var a = new List<Act>();
                for (int i = 0; i < Lang.Codes.Length; i++)
                {
                    string code = Lang.Codes[i];
                    a.Add(A(Lang.Names[i], code == Lang.Code ? BtnKind.Primary : BtnKind.Secondary, w => w.SetLanguage(code)));
                }
                return a;
            }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.game.title"),
            Why = Lang.T("wiz.game.why"),
            Check = () =>
            {
                var games = Checks.GameDirs();
                if (games.Count == 0) return new Result(State.Missing, Lang.T("wiz.game.nogame"));
                var missing = games.FindAll(g => !Checks.PluginInstalled(g));
                if (missing.Count > 0) return new Result(State.Missing, Lang.F("wiz.game.noplugin", missing[0]));
                return new Result(State.Ok, Lang.F("wiz.game.ok", games[0]));
            },
            Actions = () =>
            {
                var a = new List<Act>();
                if (Checks.GameDirs().Count > 0 && File.Exists(Checks.PluginSource))
                    a.Add(A(Lang.T("wiz.game.install"), BtnKind.Primary, w =>
                    {
                        foreach (string g in Checks.GameDirs()) { string msg; Checks.InstallPlugin(g, out msg); w.Say(msg); }
                    }));
                return a;
            }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.wmdc.title"),
            Why = Lang.T("wiz.wmdc.why"),
            Check = () =>
            {
                if (!Checks.WmdcInstalled) return new Result(State.Missing, Lang.T("wiz.wmdc.none"));
                if (!Checks.WmdcTuned) return new Result(State.Missing, Lang.T("wiz.wmdc.untuned"));
                return new Result(State.Ok, Lang.T("wiz.wmdc.ok"));
            },
            Actions = () =>
            {
                var a = new List<Act>();
                if (Checks.WmdcInstalled && !Checks.WmdcTuned)
                    a.Add(A(Lang.T("wiz.wmdc.fix"), BtnKind.Primary, w => w.Say(Lang.T(Checks.TuneWmdc() ? "wiz.wmdc.fixed" : "wiz.wmdc.fix_fail"))));
                a.Add(A(Lang.T("wiz.wmdc.how"), Checks.WmdcInstalled ? BtnKind.Ghost : BtnKind.Primary, w => OpenDoc(Docs.Path("devices"))));
                return a;
            }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.node.title"),
            Why = Lang.T("wiz.node.why"),
            Check = () =>
            {
                Checks.RefreshPath();
                string node = Checks.NodeVersion(), git = Checks.GitVersion();
                if (node != null && git != null) return new Result(State.Ok, Lang.F("wiz.node.ok", node, git));
                return new Result(State.Missing, (node == null ? Lang.T("wiz.node.no_node") : Lang.F("wiz.node.has_node", node)) + " " + (git == null ? Lang.T("wiz.node.no_git") : git + "."));
            },
            Actions = () =>
            {
                var a = new List<Act>();
                Checks.RefreshPath();
                if (Checks.NodeVersion() == null) a.Add(A(Lang.T("wiz.node.install_node"), BtnKind.Primary, w => w.RunTask("winget", "install --id OpenJS.NodeJS.LTS -e --silent --accept-package-agreements --accept-source-agreements", null)));
                if (Checks.GitVersion() == null) a.Add(A(Lang.T("wiz.node.install_git"), BtnKind.Primary, w => w.RunTask("winget", "install --id Git.Git -e --silent --accept-package-agreements --accept-source-agreements", null)));
                if (a.Count > 0) a.Add(A(Lang.T("wiz.node.site"), BtnKind.Ghost, w => Process.Start("https://nodejs.org/")));
                return a;
            }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.router.title"),
            Why = Lang.T("wiz.router.why"),
            Check = () => Checks.RouterInstalled ? new Result(State.Ok, Lang.T("wiz.router.ok")) : new Result(State.Missing, Lang.T("wiz.router.missing")),
            Actions = () => Checks.RouterInstalled ? new List<Act>() : new List<Act> {
                A(Lang.T("wiz.router.run"), BtnKind.Primary, w => w.RunScript("setup.ps1", "-SkipCf")) }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.map.title"),
            Why = Lang.T("wiz.map.why"),
            Check = () =>
            {
                bool map = Checks.MapReady, graph = Checks.GraphReady;
                if (map && graph) return new Result(State.Ok, Lang.T("wiz.map.ok"));
                return new Result(State.Missing, ((map ? "" : Lang.T("wiz.map.no_map") + " ") + (graph ? "" : Lang.T("wiz.map.no_graph")) +
                    (Checks.RouterInstalled ? "" : " " + Lang.T("wiz.map.need_router"))).Trim());
            },
            Actions = () =>
            {
                if (!Checks.RouterInstalled) return new List<Act>();    // najpierw poprzedni krok
                bool done = Checks.MapReady && Checks.GraphReady;
                return new List<Act> { A(Lang.T(done ? "wiz.map.rerun" : "wiz.map.run"), done ? BtnKind.Secondary : BtnKind.Primary, w => w.RunScript("prepare-data.ps1", "")) };
            }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.voice.title"),
            Required = false,
            Why = Lang.T("wiz.voice.why"),
            Check = () =>
            {
                var v = Voices.List();
                if (v.Count == 0) return new Result(State.Optional, Lang.T("wiz.voice.none"));
                var names = v.ConvertAll(x => x.Name);
                string list = string.Join(", ", names.GetRange(0, Math.Min(4, names.Count)).ToArray());
                return new Result(State.Ok, Lang.F("wiz.voice.ok", list + (names.Count > 4 ? Lang.F("wiz.voice.more", names.Count - 4) : "")));
            },
            Actions = () => new List<Act> {
                A(Lang.T("voice.add_am"), BtnKind.Primary, w => w.AddAutomapa()),
                A(Lang.T("voice.add_tt"), BtnKind.Secondary, w => w.AddTomTom()) }
        });

        l.Add(new Step
        {
            Title = Lang.T("wiz.device.title"),
            Why = Lang.T("wiz.device.why"),
            Check = () => Checks.DeviceBuilt ? new Result(State.Ok, Lang.T("wiz.device.ok")) : new Result(State.Missing, Lang.T("wiz.device.missing")),
            Actions = () =>
            {
                if (Checks.DeviceBuilt || !File.Exists(Path.Combine(Paths.Root, "build.ps1"))) return new List<Act>();
                return new List<Act> { A(Lang.T("wiz.device.build"), BtnKind.Primary, w => w.RunScript("setup.ps1", "-SkipRouter", () => w.RunScript("build.ps1", ""))) };
            }
        });
        return l;
    }
    public static bool RequiredOk()
    {
        foreach (var s in Steps()) if (s.Required && s.Check().State != State.Ok) return false;
        return true;
    }

    static void OpenDoc(string p)
    {
        try { Process.Start(File.Exists(p) ? p : Paths.Root); } catch { }
    }

    // ================= okno =================
    readonly Settings cfg;
    List<Step> steps;
    readonly List<Result> results = new List<Result>();
    int cur;
    bool busy;
    public bool Completed;

    Panel stepper, statusBox;
    Label title, why;
    FlowLayoutPanel actions;
    LogView log;
    Label progress;
    Btn back, next, recheck;
    Panel finish;
    Switch swDesktop, swStart, swAutostart;
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 500 };
    DateTime taskStart;

    public SetupWizard(Settings cfg, string startAt)
    {
        this.cfg = cfg;
        steps = Steps();
        Text = Lang.T("wiz.window");
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Theme.P(940), Theme.P(620));
        MinimumSize = new Size(Theme.P(820), Theme.P(560));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        ShowInTaskbar = false;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        BuildUi();
        RecheckAll();
        cur = 0;
        if (startAt != null) { int i = steps.FindIndex(s => s.Title == startAt); if (i >= 0) cur = i; }
        else { int i = results.FindIndex(r => r.State == State.Missing); if (i >= 0) cur = i; }
        ShowStep();
        tick.Tick += (s, e) => { if (busy) progress.Text = Lang.F("wiz.running", (DateTime.Now - taskStart).ToString(@"mm\:ss")); };
        tick.Start();
    }

    void RecheckAll()
    {
        results.Clear();
        foreach (var s in steps) { Result r; try { r = s.Check(); } catch (Exception e) { r = new Result(State.Missing, Lang.F("wiz.check_error", e.Message)); } results.Add(r); }
        if (stepper != null) stepper.Invalidate();
    }

    int Total { get { return steps.Count + 1; } }     // + krok "Gotowe"

    void BuildUi()
    {
        stepper = new DoubleBufferedPanel { Dock = DockStyle.Left, Width = Theme.P(270), BackColor = Theme.Navy };
        stepper.Paint += PaintStepper;
        stepper.MouseClick += (s, e) =>
        {
            int i = (e.Y - Theme.P(108)) / Theme.P(52);
            if (!busy && i >= 0 && i < Total) { cur = i; ShowStep(); }
        };
        stepper.Cursor = Cursors.Hand;

        var main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(Theme.P(40), Theme.P(34), Theme.P(40), Theme.P(20)) };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(56), BackColor = Theme.Bg };
        back = new Btn(Lang.T("wiz.back")) { Width = Theme.P(110) };
        back.Click += (s, e) => { if (cur > 0) { cur--; ShowStep(); } };
        recheck = new Btn(Lang.T("wiz.recheck"), BtnKind.Ghost) { Glyph = "" }; recheck.AutoWidth();
        recheck.Click += (s, e) => { RecheckAll(); ShowStep(); };
        next = new Btn(Lang.T("wiz.next"), BtnKind.Primary) { Width = Theme.P(150) };
        next.Click += (s, e) => Next();
        bottom.Controls.Add(back); bottom.Controls.Add(recheck); bottom.Controls.Add(next);
        bottom.Resize += (s, e) =>
        {
            int y = Theme.P(12);
            next.Location = new Point(bottom.Width - next.Width, y);
            back.Location = new Point(next.Left - back.Width - Theme.P(10), y);
            recheck.Location = new Point(0, y);
        };

        title = new Label { Dock = DockStyle.Top, Height = Theme.P(48), Font = Theme.H1, ForeColor = Theme.Ink };
        why = new Label { Dock = DockStyle.Top, Height = Theme.P(86), Font = Theme.Text(10f), ForeColor = Theme.Ink };

        statusBox = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = Theme.P(76), BackColor = Theme.Bg };
        statusBox.Paint += PaintStatus;

        actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.P(58), BackColor = Theme.Bg, Padding = new Padding(0, Theme.P(14), 0, 0) };
        progress = new Label { Dock = DockStyle.Top, Height = Theme.P(26), ForeColor = Theme.Muted, Font = Theme.Body };

        var sheet = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(1) };
        sheet.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, sheet.Width - 1, sheet.Height - 1); };
        log = new LogView { Dock = DockStyle.Fill };
        sheet.Controls.Add(log);

        // ostatni krok: skroty
        finish = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        var fl = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, BackColor = Theme.Bg, Padding = new Padding(0, Theme.P(6), 0, 0) };
        swDesktop = new Switch(Lang.T("wiz.desktop"), !File.Exists(ShortcutPath(Environment.SpecialFolder.DesktopDirectory)));
        swStart = new Switch(Lang.T("wiz.startmenu"), true);
        swAutostart = new Switch(Lang.T("set.autostart"), Checks.AutostartEnabled);
        foreach (var sw in new[] { swDesktop, swStart, swAutostart }) { sw.Margin = new Padding(0, 0, 0, Theme.P(10)); fl.Controls.Add(sw); }
        finish.Controls.Add(fl);

        main.Controls.Add(sheet);
        main.Controls.Add(finish);
        main.Controls.Add(progress);
        main.Controls.Add(actions);
        main.Controls.Add(statusBox);
        main.Controls.Add(why);
        main.Controls.Add(title);
        main.Controls.Add(bottom);

        Controls.Add(main);
        Controls.Add(stepper);
    }

    class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

    void PaintStepper(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        g.DrawString(Lang.T("wiz.title"), Theme.Sign(17f), Brushes.White, Theme.P(28), Theme.P(32));
        using (var b = new SolidBrush(Theme.NavyText)) g.DrawString("ETSNavi " + Program.Version, Theme.Small, b, Theme.P(30), Theme.P(62));
        int y0 = Theme.P(108), h = Theme.P(52), r = Theme.P(13), cx = Theme.P(42);
        for (int i = 0; i < Total; i++)
        {
            int y = y0 + i * h, cy = y + h / 2;
            // linia laczaca kroki jak trasa
            if (i < Total - 1)
            {
                bool done = i < results.Count && results[i].State != State.Missing;
                using (var p = new Pen(done ? Theme.Route : Theme.Mix(Theme.Navy, Theme.Idle, 0.45f), Theme.P(3))) g.DrawLine(p, cx, cy + r, cx, cy + h - r);
            }
            if (i == cur)
                using (var path = Theme.Round(new Rectangle(Theme.P(14), y + 3, stepper.Width - Theme.P(28), h - 6), Theme.P(8)))
                using (var b = new SolidBrush(Theme.NavyLight)) g.FillPath(b, path);
            Color dot; string mark;
            if (i == steps.Count) { dot = Completed ? Theme.Ok : Theme.Mix(Theme.Navy, Theme.Idle, 0.5f); mark = ""; }
            else
            {
                var st = results[i].State;
                dot = st == State.Ok ? Theme.Ok : st == State.Optional ? Theme.Amber : Theme.Bad;
                mark = st == State.Ok ? "" : (i + 1).ToString();
            }
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var f = mark.Length == 1 && mark[0] > 0xE000 ? new Font("Segoe MDL2 Assets", 9f) : Theme.Text(9f, FontStyle.Bold))
                g.DrawString(mark, f, Brushes.White, new RectangleF(cx - r, cy - r + 1, 2 * r, 2 * r), sf);
            string name = i == steps.Count ? Lang.T("wiz.last.step") : steps[i].Title;
            using (var b = new SolidBrush(i == cur ? Color.White : Theme.NavyText))
                g.DrawString(name, i == cur ? Theme.Text(10f, FontStyle.Bold) : Theme.Text(10f), b, new RectangleF(cx + r + Theme.P(14), y, stepper.Width - cx - r - Theme.P(24), h), new StringFormat { LineAlignment = StringAlignment.Center });
        }
    }

    void PaintStatus(object sender, PaintEventArgs e)
    {
        if (cur >= steps.Count) return;
        Graphics g = e.Graphics; Theme.Smooth(g);
        Result r = results[cur];
        Color c = r.State == State.Ok ? Theme.Ok : r.State == State.Optional ? Theme.Amber : Theme.Bad;
        var rect = new Rectangle(0, Theme.P(4), statusBox.Width - 1, statusBox.Height - Theme.P(8));
        using (var path = Theme.Round(rect, Theme.P(10)))
        {
            using (var b = new SolidBrush(Theme.Mix(c, Color.White, 0.88f))) g.FillPath(b, path);
            using (var p = new Pen(Theme.Mix(c, Color.White, 0.55f))) g.DrawPath(p, path);
        }
        using (var b = new SolidBrush(c)) g.FillRectangle(b, rect.X, rect.Y + Theme.P(12), Theme.P(4), rect.Height - Theme.P(24));
        string head = Lang.T(r.State == State.Ok ? "wiz.ok" : r.State == State.Optional ? "wiz.optional" : "wiz.todo");
        using (var b = new SolidBrush(Theme.Mix(c, Theme.Ink, 0.45f))) g.DrawString(head, Theme.H3, b, Theme.P(20), rect.Y + Theme.P(10));
        using (var b = new SolidBrush(Theme.Ink)) g.DrawString(r.Detail, Theme.Body, b, new RectangleF(Theme.P(20), rect.Y + Theme.P(32), rect.Width - Theme.P(32), rect.Height - Theme.P(34)));
    }

    void ShowStep()
    {
        bool last = cur == steps.Count;
        finish.Visible = last;
        statusBox.Visible = !last;
        actions.Visible = !last;
        progress.Visible = !last && (busy || progress.Text.Length > 0);
        log.Parent.Visible = !last && (busy || log.Items.Count > 0);   // dziennik dopiero, gdy cos sie dzieje
        if (last)
        {
            title.Text = Lang.T("wiz.last.title");
            int missing = results.FindAll(r => r.State == State.Missing).Count;
            why.Text = missing == 0
                ? Lang.T("wiz.last.all")
                : Lang.F("wiz.last.some", missing);
            actions.Controls.Clear();
            next.Text = Lang.T("wiz.finish");
        }
        else
        {
            Step s = steps[cur];
            title.Text = s.Title;
            why.Text = s.Why;
            actions.Controls.Clear();
            List<Act> acts;
            try { acts = s.Actions(); } catch { acts = new List<Act>(); }
            foreach (Act a in acts)
            {
                Act act = a;
                var b = new Btn(a.Label, a.Kind) { Margin = new Padding(0, 0, Theme.P(10), 0) };
                b.AutoWidth();
                b.Enabled = !busy;
                b.Click += (o, e) => { act.Run(this); if (!busy) { RecheckAll(); ShowStep(); } };
                actions.Controls.Add(b);
            }
            next.Text = Lang.T("wiz.next");
        }
        back.Enabled = cur > 0 && !busy;
        next.Enabled = !busy;
        statusBox.Invalidate();
        stepper.Invalidate();
    }

    void Next()
    {
        if (cur < steps.Count) { cur++; ShowStep(); return; }
        // zakonczenie: skroty
        try
        {
            if (swDesktop.Checked) MakeShortcut(ShortcutPath(Environment.SpecialFolder.DesktopDirectory));
            if (swStart.Checked) MakeShortcut(ShortcutPath(Environment.SpecialFolder.Programs));
            Checks.SetAutostart(swAutostart.Checked);
        }
        catch (Exception e) { MessageBox.Show(this, Lang.F("wiz.shortcut_fail", e.Message), "ETSNavi"); }
        Completed = true;
        Close();
    }

    public void SaveShots(string file)
    {
        for (int i = 0; i < Total; i++)
        {
            cur = i; ShowStep(); Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.ChangeExtension(file, null) + "_kreator_" + (i + 1) + ".png", System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }

    static string ShortcutPath(Environment.SpecialFolder f) { return Path.Combine(Environment.GetFolderPath(f), "ETSNavi.lnk"); }

    static void MakeShortcut(string lnkPath)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object sh = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
        Type lt = lnk.GetType();
        string exe = Paths.InBin("ETSNavi.exe");
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exe });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Paths.Bin });
        lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { exe + ",0" });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { Lang.T("wiz.shortcut_desc") });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
    }

    // ================= dlugie zadania z podgladem =================

    public void Say(string line) { Log("kreator", line); }

    // zmiana jezyka w pierwszym kroku: wczytujemy teksty i odswiezamy okno
    public bool LanguageChanged;
    public void SetLanguage(string code)
    {
        if (code == Lang.Code) return;
        cfg.Language = code;
        Lang.Load(Paths.InBin("lang"), code);
        LanguageChanged = true;
        steps = Steps();
        Text = Lang.T("wiz.window");
        back.Text = Lang.T("wiz.back"); recheck.Text = Lang.T("wiz.recheck"); recheck.AutoWidth();
        swDesktop.Text = Lang.T("wiz.desktop"); swStart.Text = Lang.T("wiz.startmenu"); swAutostart.Text = Lang.T("set.autostart");
        RecheckAll();
        ShowStep();
    }

    void Log(string src, string line)
    {
        if (IsDisposed) return;
        BeginInvoke(new Action(() => log.AddLines(new List<string[]> { new[] { DateTime.Now.ToString("HH:mm:ss"), src, line } })));
    }

    public void RunScript(string script, string args, Action then = null)
    {
        string path = Path.Combine(Paths.Root, script);
        if (!File.Exists(path)) { Say(Lang.F("wiz.missing_script", script)); return; }
        RunTask("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\" " + args, then);
    }

    public void RunTask(string exe, string args, Action then)
    {
        if (busy) return;
        busy = true; taskStart = DateTime.Now;
        ShowStep();
        Say(Lang.F("wiz.run", Path.GetFileName(exe) + " " + args));
        new Thread(() =>
        {
            int rc = ProcRunner.RunIn(Paths.Root, exe, args, Log, Path.GetFileNameWithoutExtension(exe), 3 * 3600 * 1000);
            Say(rc == 0 ? Lang.T("wiz.rc_ok") : Lang.F("wiz.rc_err", rc));
            Checks.RefreshPath();
            BeginInvoke(new Action(() =>
            {
                busy = false; progress.Text = Lang.T(rc == 0 ? "wiz.done" : "wiz.done_err");
                if (rc == 0 && then != null) { then(); return; }
                RecheckAll(); ShowStep();
            }));
        }) { IsBackground = true }.Start();
    }

    public void AddAutomapa()
    {
        using (var d = new OpenFileDialog { Title = Lang.T("voice.pick_am"), Filter = Lang.T("voice.filter_am") })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string script = Path.Combine(Paths.Root, @"src\tools\voice\extract_automapa.mjs");
            string id = Voices.IdFromFile(d.FileName);
            RunTask("node", "\"" + script + "\" \"" + d.FileName + "\" \"" + Path.Combine(Paths.Voices, id) + "\"", () => { cfg.Voice = id; RecheckAll(); ShowStep(); });
        }
    }

    public void AddTomTom()
    {
        using (var d = new FolderBrowserDialog { Description = Lang.T("voice.pick_tt") })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string dir = d.SelectedPath;
            string tools = Path.Combine(Paths.Root, @"src\tools\voice");
            Action extract = () => RunTask("node", "\"" + Path.Combine(tools, "extract.mjs") + "\" \"" + dir + "\" \"" + Paths.Voices + "\"", null);
            if (!Directory.Exists(Path.Combine(tools, "node_modules"))) RunTask("cmd.exe", "/c cd /d \"" + tools + "\" && npm install --no-audit --no-fund", extract);
            else extract();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (busy && MessageBox.Show(this, Lang.T("wiz.busy_close"), "ETSNavi", MessageBoxButtons.YesNo) == DialogResult.No) e.Cancel = true;
        base.OnFormClosing(e);
    }
}
