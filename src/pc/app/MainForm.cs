// Glowne okno ETSNavi na PC: Jazda (serwer, stan, dziennik), Nawigacja (wgrywanie), Lektor, Ustawienia.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

class MainForm : Form
{
    readonly Settings cfg = new Settings();
    readonly ProcRunner server, hub, sim, usb;
    readonly Queue<string> pending = new Queue<string>();
    readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer { Interval = 200 };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly bool preview;
    StreamWriter logFile;
    bool quitting, busy;

    // stan (z logow)
    int navClients; string navFps = "", agentName = "";
    string game = "nie", router = "czeka";

    // kontrolki
    Panel content;
    readonly List<NavItem> navItems = new List<NavItem>();
    readonly List<Control> pages = new List<Control>();
    RouteStatus route;
    LogView log;
    Btn btnServer, btnSim, btnDeploy;
    Switch showStats;
    Label agentLabel, deployHint, deployNote;
    Segmented method;
    TextBox devDir;
    Switch swApp, swMap, swVoice, swGfx;
    Panel voiceList, checkList;
    string lastTitle = "";

    public MainForm(bool startInTray) : this(startInTray, false) { }

    // preview: bez uruchamiania procesow (zrzuty ekranu do dokumentacji: ETSNavi.exe --screenshot plik)
    public MainForm(bool startInTray, bool preview)
    {
        this.preview = preview;
        using (var g = CreateGraphics()) Theme.S = g.DpiX / 96f;
        Text = "ETSNavi";
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Theme.P(1000), Theme.P(660));
        MinimumSize = new Size(Theme.P(860), Theme.P(560));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        try { if (!preview) logFile = new StreamWriter(Path.Combine(Paths.Root, "etsnavi.log"), true, new UTF8Encoding(false)) { AutoFlush = true }; } catch { }

        server = new ProcRunner("serwer", Paths.InBin("EtsServer.exe"),
            () => "--root \"" + Paths.Root + "\" --voice " + Paths.VoiceMode(cfg.Voice), Log);
        hub = new ProcRunner("agent", Paths.InBin("ce.exe"), () => "hub", Log);
        sim = new ProcRunner("symulator", Paths.InBin("Simulator.exe"), () => "--nokeys", Log);
        // przekaznik USB dla tabletu z Androidem (adb forward <-> serwer na 127.0.0.1:47001)
        usb = new ProcRunner("usb", Paths.InBin("AdbRelay.exe"), () => AndroidDevice.Adb != null ? "--adb \"" + AndroidDevice.Adb + "\"" : "", Log);

        BuildUi();
        SetupTray();
        uiTimer.Tick += (s, e) => FlushLog();
        uiTimer.Start();

        Log("etsnavi", Lang.F("app.root", Paths.Root));
        if (!preview)
        {
            hub.Start();
            UpdateUsbRelay();
            if (cfg.AutoStart) StartServer();
        }
        if (startInTray) { WindowState = FormWindowState.Minimized; ShowInTaskbar = false; Load += (s, e) => Hide(); }
        Shown += (s, e) =>
        {
            // pierwsze uruchomienie albo czegos brakuje: kreator instalacji
            if (!preview && !startInTray && (!cfg.GetBool("instalacja", false) || !SetupWizard.RequiredOk()))
                BeginInvoke(new Action(() => OpenWizard()));
        };
    }

    // ================= uklad =================

    void BuildUi()
    {
        // ---- panel boczny ----
        var side = new Panel { Dock = DockStyle.Left, Width = Theme.P(220), BackColor = Theme.Navy };
        var brand = new Panel { Dock = DockStyle.Top, Height = Theme.P(92), BackColor = Theme.Navy };
        brand.Paint += (s, e) =>
        {
            Theme.Smooth(e.Graphics);
            if (Icon != null) e.Graphics.DrawIcon(new Icon(Icon, Theme.P(36), Theme.P(36)), new Rectangle(Theme.P(24), Theme.P(28), Theme.P(36), Theme.P(36)));
            e.Graphics.DrawString("ETSNavi", Theme.Sign(17f), Brushes.White, Theme.P(68), Theme.P(26));
            using (var b = new SolidBrush(Theme.NavyText)) e.Graphics.DrawString(Lang.T("app.tagline"), Theme.Small, b, Theme.P(70), Theme.P(54));
        };
        var foot = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(70), BackColor = Theme.Navy };
        agentLabel = new Label { Dock = DockStyle.Fill, ForeColor = Theme.NavyText, Font = Theme.Small, Padding = new Padding(Theme.P(24), Theme.P(10), Theme.P(10), 0) };
        foot.Controls.Add(agentLabel);
        var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Navy, Padding = new Padding(0, Theme.P(8), 0, 0) };
        string[][] items = { new[] { Lang.T("nav.drive"), "\uE804" }, new[] { Lang.T("nav.device"), "\uE707" }, new[] { Lang.T("nav.voice"), "\uE767" }, new[] { Lang.T("nav.settings"), "\uE713" } };
        for (int i = 0; i < items.Length; i++)
        {
            int idx = i;
            var n = new NavItem(items[i][0], items[i][1]) { Width = Theme.P(220), Margin = new Padding(0) };
            n.Click += (s, e) => ShowPage(idx);
            navItems.Add(n);
            menu.Controls.Add(n);
        }
        side.Controls.Add(menu);
        side.Controls.Add(foot);
        side.Controls.Add(brand);

        content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(Theme.P(32), Theme.P(26), Theme.P(32), Theme.P(26)) };
        pages.Add(DrivePage());
        pages.Add(DevicePage());
        pages.Add(VoicePage());
        pages.Add(SettingsPage());
        foreach (var p in pages) { p.Dock = DockStyle.Fill; p.Visible = false; content.Controls.Add(p); }

        Controls.Add(content);
        Controls.Add(side);
        ShowPage(0);
        UpdateStatus();
    }

    void ShowPage(int i)
    {
        for (int k = 0; k < pages.Count; k++) { pages[k].Visible = k == i; navItems[k].Selected = k == i; navItems[k].Invalidate(); }
        if (i == 2) FillVoices();
        if (i == 3) FillChecks();
    }

    // naglowek strony: tytul + jedno zdanie, co tu sie robi
    static Control Header(string title, string lead)
    {
        var p = new Panel { Dock = DockStyle.Top, Height = Theme.P(74), BackColor = Theme.Bg };
        p.Paint += (s, e) =>
        {
            Theme.Smooth(e.Graphics);
            using (var b = new SolidBrush(Theme.Ink)) e.Graphics.DrawString(title, Theme.H1, b, -Theme.P(2), 0);
            using (var b = new SolidBrush(Theme.Muted)) e.Graphics.DrawString(lead, Theme.Body, b, new RectangleF(0, Theme.P(40), p.Width, Theme.P(34)));
        };
        return p;
    }

    static Panel Spacer(int h) { return new Panel { Dock = DockStyle.Top, Height = Theme.P(h), BackColor = Theme.Bg }; }

    // biala powierzchnia z cienka ramka (tlo pod lista/dziennikiem)
    static Panel Sheet()
    {
        var p = new Panel { BackColor = Theme.Surface, Padding = new Padding(1) };
        p.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1); };
        p.Resize += (s, e) => p.Invalidate();
        return p;
    }

    // ---------------- Jazda ----------------
    Control DrivePage()
    {
        var page = new Panel { BackColor = Theme.Bg };

        // ekran trasy: granatowy jak nawigacja, z przyciskami
        var hero = new Panel { Dock = DockStyle.Top, Height = Theme.P(196), BackColor = Theme.Navy, Padding = new Padding(Theme.P(4)) };
        hero.Resize += (s, e) => { using (var path = Theme.Round(new Rectangle(0, 0, hero.Width, hero.Height), Theme.P(14))) hero.Region = new Region(path); };
        route = new RouteStatus { Dock = DockStyle.Top };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Navy, Padding = new Padding(Theme.P(22), Theme.P(6), 0, 0) };
        btnServer = new Btn(Lang.T("drive.start"), BtnKind.Primary) { Glyph = "\uE768" };
        btnServer.AutoWidth(); btnServer.Width = Math.Max(btnServer.Width, Theme.P(190));
        btnServer.Click += (s, e) => { if (server.Wanted) StopServer(); else StartServer(); };
        btnSim = new Btn(Lang.T("drive.sim"), BtnKind.OnNavy) { Glyph = "\uE7FC" };
        btnSim.AutoWidth(); btnSim.Width = Math.Max(btnSim.Width, Theme.P(190));
        btnSim.Margin = new Padding(Theme.P(10), 3, 3, 3);
        btnSim.Click += (s, e) => ToggleSim();
        bar.Controls.Add(btnServer); bar.Controls.Add(btnSim);
        hero.Controls.Add(bar);
        hero.Controls.Add(route);

        var logHead = new Panel { Dock = DockStyle.Top, Height = Theme.P(46), BackColor = Theme.Bg };
        logHead.Paint += (s, e) => { Theme.Smooth(e.Graphics); using (var b = new SolidBrush(Theme.Ink)) e.Graphics.DrawString(Lang.T("drive.log"), Theme.H2, b, -Theme.P(1), Theme.P(16)); };
        showStats = new Switch(Lang.T("drive.stats"), false) { Dock = DockStyle.Right };
        logHead.Controls.Add(showStats);

        var sheet = Sheet(); sheet.Dock = DockStyle.Fill;
        log = new LogView { Dock = DockStyle.Fill };
        sheet.Controls.Add(log);

        page.Controls.Add(sheet);
        page.Controls.Add(logHead);
        page.Controls.Add(Spacer(6));
        page.Controls.Add(hero);
        page.Controls.Add(Header(Lang.T("drive.title"), Lang.T("drive.lead")));
        return page;
    }

    // ---------------- Nawigacja ----------------
    static readonly string[] MethodIds = { "agent", "rapi", "disk", "android" };
    static readonly string[] MethodHelp = { Lang.T("dev.h_agent"), Lang.T("dev.h_rapi"), Lang.T("dev.h_disk"), Lang.T("dev.h_android") };
    bool IsAndroid { get { return Method == "android"; } }

    // przekaznik USB dziala w tle tylko przy metodzie "Tablet Android"
    void UpdateUsbRelay()
    {
        if (preview) return;
        bool want = cfg.DeployMethod == "android";
        if (want && !usb.Wanted)
        {
            if (!File.Exists(Paths.InBin("AdbRelay.exe"))) { Log("usb", Lang.F("dep.missing", Paths.InBin("AdbRelay.exe"))); return; }
            usb.Start();
        }
        else if (!want && usb.Wanted) usb.Stop();
    }

    // strona Nawigacja wg metody: tablet ma staly folder, inna notke i nie potrzebuje grafik
    void ApplyMethodUi()
    {
        deployHint.Text = MethodHelp[method.Selected];
        devDir.ReadOnly = IsAndroid;
        if (IsAndroid) devDir.Text = AndroidDevice.Dir;
        swGfx.Visible = !IsAndroid;
        if (deployNote != null) deployNote.Text = Lang.T(IsAndroid ? "dev.note_android" : "dev.note");
    }

    Control DevicePage()
    {
        var page = new Panel { BackColor = Theme.Bg };
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Bg };

        body.Controls.Add(Caption(Lang.T("dev.how")));
        method = new Segmented(Lang.T("dev.m_agent"), Lang.T("dev.m_rapi"), Lang.T("dev.m_disk"), Lang.T("dev.m_android")) { Width = Theme.P(680) };
        method.Selected = Math.Max(0, Array.IndexOf(MethodIds, cfg.DeployMethod));
        method.SelectedChanged += (s, e) => { cfg.DeployMethod = Method; devDir.Text = ""; ApplyMethodUi(); UpdateUsbRelay(); };
        body.Controls.Add(method);
        deployHint = new Label { Text = MethodHelp[method.Selected], ForeColor = Theme.Muted, Font = Theme.Body, AutoSize = false, Width = Theme.P(680), Height = Theme.P(48), Margin = new Padding(0, Theme.P(8), 0, Theme.P(14)) };
        body.Controls.Add(deployHint);

        body.Controls.Add(Caption(Lang.T("dev.folder")));
        var row = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, Theme.P(16)) };
        devDir = new TextBox { Width = Theme.P(420), Font = Theme.Text(10.5f), Text = cfg.DevicePath, Margin = new Padding(0, Theme.P(5), Theme.P(8), 0) };
        SetCue(devDir, Lang.T("dev.folder_cue"));
        var detect = new Btn(Lang.T("dev.detect")) { Glyph = "\uE721" }; detect.AutoWidth();
        detect.Click += (s, e) => Background("wykrywanie", () =>
        {
            if (IsAndroid)
            {
                string tab = AndroidDevice.Detect(Log);
                if (tab != null) Log("wgrywanie", Lang.F("dev.android_found", tab));
                return;
            }
            string d = Deploy.DetectDir(Method == "agent" && !AgentConnected() && RapiConnected() ? "rapi" : Method, Log);
            Invoke(new Action(() => { if (d != null) devDir.Text = d; }));
            Log("wgrywanie", d == null ? Lang.T("dev.not_found") : Lang.F("dev.found", d));
        });
        row.Controls.Add(devDir); row.Controls.Add(detect);
        body.Controls.Add(row);

        body.Controls.Add(Caption(Lang.T("dev.what")));
        var what = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, Theme.P(6)) };
        swApp = new Switch(Lang.T("dev.app"), true); swMap = new Switch(Lang.T("dev.map"), false); swVoice = new Switch(Lang.T("dev.voice"), false); swGfx = new Switch(Lang.T("dev.gfx"), false);
        foreach (var sw in new[] { swApp, swMap, swVoice, swGfx }) { sw.Margin = new Padding(0, 0, Theme.P(22), 0); what.Controls.Add(sw); }
        body.Controls.Add(what);
        var all = new Btn(Lang.T("dev.all"), BtnKind.Ghost); all.AutoWidth();
        all.Margin = new Padding(0, 0, 0, Theme.P(18));
        all.Click += (s, e) => { swApp.Checked = swMap.Checked = swVoice.Checked = swGfx.Checked = true; };
        body.Controls.Add(all);

        btnDeploy = new Btn(Lang.T("dev.upload"), BtnKind.Primary) { Glyph = "\uE898" }; btnDeploy.AutoWidth();
        btnDeploy.Width = Math.Max(btnDeploy.Width, Theme.P(220)); btnDeploy.Height = Theme.P(42);
        btnDeploy.Click += (s, e) => DoDeploy();
        var deployRow = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Bg, Margin = new Padding(0) };
        deployRow.Controls.Add(btnDeploy);
        var shot = new Btn(Lang.T("dev.shot")) { Glyph = "\uE722" }; shot.AutoWidth(); shot.Height = Theme.P(42);
        shot.Margin = new Padding(Theme.P(10), 3, 3, 3);
        shot.Click += (s, e) => TakeDeviceShot();
        deployRow.Controls.Add(shot);
        body.Controls.Add(deployRow);

        deployNote = new Label
        {
            AutoSize = false, Width = Theme.P(600), Height = Theme.P(70), Margin = new Padding(0, Theme.P(22), 0, 0), ForeColor = Theme.Muted, Font = Theme.Body,
            Text = Lang.T("dev.note")
        };
        body.Controls.Add(deployNote);
        ApplyMethodUi();

        page.Controls.Add(body);
        page.Controls.Add(Header(Lang.T("dev.title"), Lang.T("dev.lead")));
        return page;
    }

    static Label Caption(string t)
    {
        return new Label { Text = t, Font = Theme.H3, ForeColor = Theme.Ink, AutoSize = true, Margin = new Padding(0, 0, 0, Theme.P(8)) };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    static void SetCue(TextBox t, string cue) { t.HandleCreated += (s, e) => SendMessage(t.Handle, 0x1501, (IntPtr)1, cue); }

    string Method { get { return MethodIds[method.Selected]; } }

    // ---------------- Lektor ----------------
    Control VoicePage()
    {
        var page = new Panel { BackColor = Theme.Bg };
        var intro = new Label
        {
            Dock = DockStyle.Top, Height = Theme.P(84), ForeColor = Theme.Ink, Font = Theme.Body,
            Text = Lang.T("voice.intro")
        };
        var add = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.P(52), BackColor = Theme.Bg };
        var bAuto = new Btn(Lang.T("voice.add_am"), BtnKind.Primary) { Glyph = "\uE710" }; bAuto.AutoWidth();
        bAuto.Click += (s, e) => AddAutomapaVoice();
        var bTom = new Btn(Lang.T("voice.add_tt")) { Glyph = "\uE8B7" }; bTom.AutoWidth();
        bTom.Margin = new Padding(Theme.P(10), 3, 3, 3);
        bTom.Click += (s, e) => AddTomTomVoices();
        add.Controls.Add(bAuto); add.Controls.Add(bTom);
        var where = new Label
        {
            Dock = DockStyle.Top, Height = Theme.P(84), ForeColor = Theme.Muted, Font = Theme.Body,
            Text = Lang.T("voice.where").Replace("\n", "\r\n")
        };
        var sheet = Sheet(); sheet.Dock = DockStyle.Fill;
        voiceList = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        sheet.Controls.Add(voiceList);

        page.Controls.Add(sheet);
        page.Controls.Add(Spacer(6));
        page.Controls.Add(where);
        page.Controls.Add(add);
        page.Controls.Add(intro);
        page.Controls.Add(Header(Lang.T("voice.title"), Lang.T("voice.lead")));
        return page;
    }

    void FillVoices()
    {
        voiceList.SuspendLayout();
        voiceList.Controls.Clear();
        var list = Voices.List();
        if (list.Count > 0 && !list.Exists(v => v.Id == cfg.Voice))
            cfg.Voice = (list.Find(v => v.Id == "kinga") ?? list[0]).Id;
        if (list.Count == 0)
        {
            var empty = new CheckRow { Title = Lang.T("voice.none"), Detail = Lang.T("voice.none_detail"), Dot = Theme.Amber, Dock = DockStyle.Top };
            voiceList.Controls.Add(empty);
            empty.Fit(voiceList.ClientSize.Width);
        }
        for (int i = list.Count - 1; i >= 0; i--)    // Dock=Top dodaje od dolu
        {
            VoiceInfo v = list[i];
            bool used = v.Id == cfg.Voice;
            var row = new CheckRow
            {
                Title = v.Name + (used ? "  " + Lang.T("voice.used") : ""), Dot = used ? Theme.Route : Theme.Line, Dock = DockStyle.Top,
                Detail = Lang.F(v.Source == "AutoMapa" ? "voice.am" : "voice.tt", v.Count)
            };
            if (!used) row.AddAction(Lang.T("voice.use"), BtnKind.Secondary, () => UseVoice(v));
            var play = row.AddAction(Lang.T("voice.play"), BtnKind.Ghost, () => Voices.Play(v));
            play.Glyph = "\uE768"; play.AutoWidth();
            voiceList.Controls.Add(row);
            row.Fit(voiceList.ClientSize.Width);
        }
        voiceList.ResumeLayout();
    }

    void UseVoice(VoiceInfo v)
    {
        cfg.Voice = v.Id;
        Log("etsnavi", Lang.F("voice.selected", v.Name));
        if (server.Wanted) { StopServer(); StartServer(); }
        FillVoices();
        swVoice.Checked = true;
    }

    void AddAutomapaVoice()
    {
        using (var d = new OpenFileDialog { Title = Lang.T("voice.pick_am"), Filter = Lang.T("voice.filter_am") })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string file = d.FileName, id = Voices.IdFromFile(file);
            Background("lektor", () =>
            {
                int rc = Voices.AddAutomapa(file, id, Log);
                Log("lektor", rc == 0 ? Lang.F("voice.added", id) : Lang.T("voice.add_fail"));
                BeginInvoke(new Action(() => { if (rc == 0) cfg.Voice = id; FillVoices(); }));
            });
        }
    }

    void AddTomTomVoices()
    {
        using (var d = new FolderBrowserDialog { Description = Lang.T("voice.pick_tt") })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string dir = d.SelectedPath;
            Background("lektor", () =>
            {
                int rc = Voices.AddTomTom(dir, Log);
                Log("lektor", rc == 0 ? Lang.T("voice.added_tt") : Lang.T("voice.add_tt_fail"));
                BeginInvoke(new Action(FillVoices));
            });
        }
    }

    // ---------------- Ustawienia ----------------
    Control SettingsPage()
    {
        var page = new Panel { BackColor = Theme.Bg };
        var opts = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.P(226), FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Bg, Padding = new Padding(0, Theme.P(14), 0, 0) };
        var swAuto = new Switch(Lang.T("set.autostart"), Checks.AutostartEnabled);
        swAuto.CheckedChanged += (s, e) => Checks.SetAutostart(swAuto.Checked);
        var swServer = new Switch(Lang.T("set.server_at_start"), cfg.AutoStart);
        swServer.CheckedChanged += (s, e) => cfg.AutoStart = swServer.Checked;
        var wiz = new Btn(Lang.T("set.wizard")); wiz.AutoWidth();
        wiz.Margin = new Padding(0, Theme.P(8), 0, 0);
        wiz.Click += (s, e) => OpenWizard();
        // jezyk programu i nawigacji
        var langCap = new Label { Text = Lang.T("set.language"), Font = Theme.H3, ForeColor = Theme.Ink, AutoSize = true, Margin = new Padding(0, 0, 0, Theme.P(6)) };
        var langSeg = new Segmented(Lang.Names) { Width = Theme.P(620), Margin = new Padding(0, 0, 0, Theme.P(14)) };
        langSeg.Selected = Math.Max(0, Array.IndexOf(Lang.Codes, Lang.Code));
        langSeg.SelectedChanged += (s, e) =>
        {
            string code = Lang.Codes[langSeg.Selected];
            if (code == Lang.Code) return;
            cfg.Language = code;
            if (MessageBox.Show(this, Lang.T("app.restart_lang"), "ETSNavi", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                quitting = true;
                Program.RestartRequested = true;
                Close();
            }
        };
        opts.Controls.Add(langCap); opts.Controls.Add(langSeg);
        opts.Controls.Add(swAuto); opts.Controls.Add(swServer); opts.Controls.Add(wiz);


        var sheet = Sheet(); sheet.Dock = DockStyle.Fill;
        checkList = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        sheet.Controls.Add(checkList);
        page.Controls.Add(sheet);
        page.Controls.Add(opts);
        page.Controls.Add(Header(Lang.T("set.title"), Lang.T("set.lead")));
        return page;
    }

    void FillChecks()
    {
        checkList.SuspendLayout();
        checkList.Controls.Clear();
        var rows = new List<CheckRow>();
        foreach (var st in SetupWizard.Steps())
        {
            var s = st;   // kopia dla lambd
            SetupWizard.Result r = s.Check();
            var row = new CheckRow { Title = s.Title, Detail = r.Detail, Dot = r.State == SetupWizard.State.Ok ? Theme.Ok : r.State == SetupWizard.State.Optional ? Theme.Amber : Theme.Bad, Dock = DockStyle.Top };
            if (r.State != SetupWizard.State.Ok) row.AddAction(Lang.T("set.fix"), BtnKind.Secondary, () => OpenWizard(s.Title));
            rows.Add(row);
        }
        for (int i = rows.Count - 1; i >= 0; i--) { checkList.Controls.Add(rows[i]); rows[i].Fit(checkList.ClientSize.Width); }
        checkList.ResumeLayout();
    }

    void OpenWizard(string step = null)
    {
        using (var w = new SetupWizard(cfg, step))
        {
            w.ShowDialog(this);
            if (w.Completed) cfg.SetBool("instalacja", true);
            if (w.LanguageChanged)
            {
                // caly interfejs w nowym jezyku: program uruchamia sie od nowa
                quitting = true; Program.RestartRequested = true;
                BeginInvoke(new Action(Close));
                return;
            }
        }
        FillVoices();
        if (pages[3].Visible) FillChecks();
    }

    // ================= zasobnik =================

    void SetupTray()
    {
        if (preview) return;
        tray.Icon = Icon ?? SystemIcons.Application;
        tray.Text = "ETSNavi";
        tray.Visible = true;
        var menu = new ContextMenuStrip();
        menu.Items.Add(Lang.T("app.tray_show"), null, (s, e) => ShowMain());
        menu.Items.Add(Lang.T("app.tray_toggle"), null, (s, e) => { if (server.Wanted) StopServer(); else StartServer(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Lang.T("app.tray_quit"), null, (s, e) => { quitting = true; Close(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => ShowMain();
        Resize += (s, e) => { if (WindowState == FormWindowState.Minimized) { Hide(); ShowInTaskbar = false; } };
    }

    void ShowMain() { Show(); ShowInTaskbar = true; WindowState = FormWindowState.Normal; Activate(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // zamkniecie okna chowa program do zasobnika, gdy serwer dziala; "Zakoncz" w menu zasobnika zamyka naprawde
        if (!preview && !quitting && e.CloseReason == CloseReason.UserClosing && server.Wanted)
        {
            e.Cancel = true;
            Hide(); ShowInTaskbar = false;
            tray.ShowBalloonTip(3000, Lang.T("app.tray_bg_title"), Lang.T("app.tray_bg_text"), ToolTipIcon.Info);
            return;
        }
        if (!preview) { server.Stop(); sim.Stop(); hub.Stop(); usb.Stop(); }
        tray.Visible = false;
        if (logFile != null) logFile.Dispose();
        base.OnFormClosing(e);
    }

    // zapisuje kazda strone do pliku PNG (plik_1.png, plik_2.png ...)
    public void SaveScreenshots(string file)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            ShowPage(i);
            Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.ChangeExtension(file, null) + "_" + (i + 1) + ".png", System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }

    // ================= serwer =================

    static bool PortFree(int port)
    {
        try { var l = new TcpListener(IPAddress.Any, port); l.Start(); l.Stop(); return true; } catch { return false; }
    }

    // czeka az port sie zwolni (do 5 s): zamykany proces potrzebuje chwili
    static bool WaitPort(int port)
    {
        for (int i = 0; i < 25; i++) { if (PortFree(port)) return true; Thread.Sleep(200); }
        return false;
    }

    void StartServer()
    {
        if (sim.Wanted) ToggleSim();
        if (!File.Exists(Paths.InBin("EtsServer.exe"))) { Log("etsnavi", Lang.T("log.no_server")); return; }
        if (!WaitPort(47001))
        {
            Log("etsnavi", Lang.T("log.port_busy"));
            foreach (string n in new[] { "EtsServer", "Simulator" })
                foreach (var p in Process.GetProcessesByName(n)) try { p.Kill(); p.WaitForExit(2000); } catch { }
        }
        game = "nie"; router = "laduje"; navClients = 0;
        server.Start();
        UpdateStatus();
    }

    void StopServer()
    {
        server.Stop();
        game = "nie"; router = "czeka"; navClients = 0;
        UpdateStatus();
        Log("etsnavi", Lang.T("log.server_stopped"));
    }

    void ToggleSim()
    {
        if (sim.Wanted)
        {
            sim.Stop(); navClients = 0; UpdateStatus();
            Log("etsnavi", Lang.T("log.sim_stopped"));
            return;
        }
        if (server.Wanted) StopServer();
        navClients = 0;
        if (!WaitPort(47001)) Log("etsnavi", Lang.T("log.port_still"));
        sim.Start();
        UpdateStatus();
        Log("etsnavi", Lang.T("log.sim_started"));
    }

    // ================= wgrywanie =================

    void DoDeploy()
    {
        if (busy) return;
        var o = new DeployOptions
        {
            Method = Method, DeviceDir = devDir.Text.Trim(), App = swApp.Checked, Map = swMap.Checked,
            Voice = swVoice.Checked, Gfx = swGfx.Checked, VoiceName = cfg.Voice,
        };
        bool restart = false, restartSim = false;
        ShowPage(0);
        if (IsAndroid)
        {
            Background("wgrywanie", () =>
            {
                bool okA = AndroidDevice.Deploy(o, Log);
                BeginInvoke(new Action(() => MessageBox.Show(this,
                    okA ? Lang.F("dev.ok_box", AndroidDevice.Dir) : Lang.T("dev.fail_box"),
                    "ETSNavi", MessageBoxButtons.OK, okA ? MessageBoxIcon.Information : MessageBoxIcon.Warning)));
            });
            return;
        }
        Background("wgrywanie", () =>
        {
            // agent jeszcze nie wgrany (pierwszy raz): jesli dziala ActiveSync, wgrywamy przez niego
            if (o.Method == "agent" && !AgentConnected() && RapiConnected())
            {
                Log("wgrywanie", Lang.T("dev.via_rapi"));
                o.Method = "rapi";
            }
            if (o.DeviceDir.Length == 0)
            {
                o.DeviceDir = Deploy.DetectDir(o.Method, Log);
                if (o.DeviceDir == null)
                {
                    Log("wgrywanie", Lang.T("dev.not_found"));
                    BeginInvoke(new Action(() => MessageBox.Show(this, Lang.T("dev.not_found_box"), "ETSNavi", MessageBoxButtons.OK, MessageBoxIcon.Warning)));
                    return;
                }
                Invoke(new Action(() => devDir.Text = o.DeviceDir));
            }
            cfg.DevicePath = o.DeviceDir;
            if (o.Method == "rapi" && o.App && (server.Wanted || sim.Wanted))
            {
                // przez RAPI nie da sie zamknac programu: prosimy aplikacje o zamkniecie przez nasz port
                restart = server.Wanted; restartSim = sim.Wanted;
                Invoke(new Action(() => { if (sim.Wanted) ToggleSim(); if (server.Wanted) StopServer(); }));
                WaitPort(47001);
                Log("wgrywanie", Lang.T("dev.closing"));
                ProcRunner.Run(Paths.InBin("EtsServer.exe"), "--sendquit", Log, "wgrywanie", 20000);
                Thread.Sleep(1500);
            }
            bool ok = Deploy.Run(o, Log);
            if (restart) Invoke(new Action(StartServer));
            if (restartSim) Invoke(new Action(ToggleSim));
            BeginInvoke(new Action(() => MessageBox.Show(this,
                ok ? Lang.F("dev.ok_box", o.DeviceDir) : Lang.T("dev.fail_box"),
                "ETSNavi", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning)));
        });
    }

    void TakeDeviceShot()
    {
        string dir = devDir.Text.Trim();
        bool android = IsAndroid;
        Background("wgrywanie", () =>
        {
            string png;
            if (android) png = AndroidDevice.Screenshot(Path.Combine(Paths.Root, "screenshots"), Log);
            else
            {
                if (dir.Length == 0) dir = Deploy.DetectDir("agent", Log) ?? "";
                png = dir.Length > 0 ? Deploy.Screenshot(dir, Path.Combine(Paths.Root, "screenshots"), Log) : null;
            }
            Log("wgrywanie", png != null ? Lang.F("dev.shot_saved", png) : Lang.T(android ? "dev.shot_fail_android" : "dev.shot_fail"));
            if (png != null) BeginInvoke(new Action(() => { try { Process.Start("explorer.exe", "/select,\"" + png + "\""); } catch { } }));
        });
    }

    static bool AgentConnected()
    {
        var lines = new List<string>();
        ProcRunner.Run(Paths.InBin("ce.exe"), "devices", (n, l) => lines.Add(l), "agent", 10000);
        return lines.Count > 0 && !lines[0].StartsWith("brak") && !lines[0].StartsWith("BLAD");
    }

    static bool RapiConnected()
    {
        return ProcRunner.Run(Paths.InBin("cetool.exe"), "info", (n, l) => { }, "rapi", 20000) == 0;
    }

    void Background(string name, Action work)
    {
        if (busy) { Log(name, Lang.T("log.wait")); return; }
        busy = true;
        btnDeploy.Enabled = false;
        new Thread(() =>
        {
            try { work(); }
            catch (Exception e) { Log(name, Lang.F("log.error", e.Message)); }
            finally { busy = false; try { BeginInvoke(new Action(() => btnDeploy.Enabled = true)); } catch { } }
        }) { IsBackground = true }.Start();
    }

    // ================= dziennik i stan =================

    void Log(string src, string line)
    {
        lock (pending) pending.Enqueue(src + "|" + line);
    }

    static readonly Regex Stats = new Regex(@"\[nawi\] S\|(\d+)\|(\d+)");
    static readonly Regex Stamp = new Regex(@"^(\d\d:\d\d:\d\d)\s+");

    void FlushLog()
    {
        string[] items;
        lock (pending) { if (pending.Count == 0) { UpdateStatus(); return; } items = pending.ToArray(); pending.Clear(); }
        var add = new List<string[]>();
        foreach (string it in items)
        {
            int i = it.IndexOf('|');
            string src = it.Substring(0, i), line = it.Substring(i + 1);
            bool stat = Track(src, line);
            Match m = Stamp.Match(line);
            string time = m.Success ? m.Groups[1].Value : DateTime.Now.ToString("HH:mm:ss");
            string text = m.Success ? line.Substring(m.Length) : line;
            if (logFile != null && !stat) logFile.WriteLine("[" + src + "] " + time + "  " + text);
            if (!stat || showStats.Checked) add.Add(new[] { time, src, text });
        }
        if (add.Count > 0) log.AddLines(add);
        UpdateStatus();
    }

    // poczatek tekstu komunikatu (przed pierwsza wstawiana wartoscia): do rozpoznawania linii z serwera w biezacym jezyku
    static bool Has(string line, string key)
    {
        string t = Lang.T(key);
        int i = t.IndexOf('{');
        if (i >= 0) t = t.Substring(0, i);
        t = t.Trim().TrimEnd(':', '(').Trim();
        return t.Length > 0 && line.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // aktualizuje stan na podstawie linii dziennika; zwraca true dla czestych statystyk
    bool Track(string src, string line)
    {
        Match m = Stats.Match(line);
        if (m.Success) { navFps = Lang.F("st.fps", m.Groups[1].Value); return true; }
        if (Has(line, "srv.nav_connected")) navClients++;
        else if (Has(line, "srv.nav_disconnected")) { navClients = Math.Max(0, navClients - 1); navFps = ""; }
        else if (Has(line, "srv.game_on")) game = "tak";
        else if (Has(line, "srv.game_off")) game = "nie";
        else if (Has(line, "srv.router_ready")) router = "gotowy";
        else if (Has(line, "srv.router_failed") || Has(line, "srv.router_exit")) router = "blad";
        else if (src == "agent" && Has(line, "hub.agent"))
        {
            string t = Lang.T("hub.agent");
            string pre = t.Substring(0, Math.Max(0, t.IndexOf('{')));
            int at = line.IndexOf(pre);
            agentName = at >= 0 ? line.Substring(at + pre.Length).Trim() : line;
            int p = agentName.IndexOf(" (");
            if (p > 0) agentName = agentName.Substring(0, p);
        }
        return false;
    }

    void UpdateStatus()
    {
        if (route == null) return;
        bool on = server.Wanted, simOn = sim.Wanted;
        var a = route.Stops[0]; var b = route.Stops[1]; var c = route.Stops[2];
        if (simOn) { a.Name = Lang.T("st.sim"); a.State = Lang.T("st.sim_state"); a.Dot = Theme.Amber; a.Live = true; }
        else
        {
            a.Name = Lang.T("st.ets2");
            a.Live = on && game == "tak";
            a.Dot = a.Live ? Theme.Ok : Theme.Idle;
            a.State = Lang.T(!on ? "st.server_off" : a.Live ? "st.game_on" : "st.game_wait");
        }
        b.Name = Lang.T("st.pc");
        b.Live = on || simOn;
        if (simOn) { b.Dot = Theme.Ok; b.State = Lang.T("st.pc_sim"); }
        else if (!on) { b.Dot = Theme.Idle; b.State = Lang.T("st.pc_off"); }
        else if (router == "gotowy") { b.Dot = Theme.Ok; b.State = Lang.T("st.pc_ready"); }
        else if (router == "blad") { b.Dot = Theme.Bad; b.State = Lang.T("st.pc_error"); }
        else { b.Dot = Theme.Amber; b.State = Lang.T("st.pc_loading"); }
        c.Name = Lang.T("st.nav");
        c.Live = navClients > 0;
        c.Dot = c.Live ? Theme.Ok : Theme.Idle;
        c.State = c.Live ? Lang.T("st.nav_on") + (navFps.Length > 0 ? ", " + navFps : "") : Lang.T("st.nav_off");
        route.Invalidate();

        string t = Lang.T(on ? "drive.stop" : "drive.start");
        if (btnServer.Text != t) { btnServer.Text = t; btnServer.Kind = on ? BtnKind.OnNavy : BtnKind.Primary; btnServer.Glyph = on ? "\uE71A" : "\uE768"; btnServer.Invalidate(); }
        string ts = Lang.T(simOn ? "drive.sim_stop" : "drive.sim");
        if (btnSim.Text != ts) btnSim.Text = ts;
        string al = (agentName.Length > 0 ? Lang.F("app.agent", agentName) : Lang.T("app.agent_none")) + "\r\nETSNavi " + Program.Version;
        if (agentLabel.Text != al) agentLabel.Text = al;
        string title = "ETSNavi" + (c.Live ? ": " + Lang.T("app.nav_connected") : on ? ": " + Lang.T("app.running") : "");
        if (title != lastTitle) { Text = title; lastTitle = title; }
        if (!preview) tray.Text = title.Length > 60 ? title.Substring(0, 60) : title;
    }
}