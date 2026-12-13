// Kontrolki rysowane recznie w stylu ETSNavi (WinForms bez zewnetrznych bibliotek).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

enum BtnKind { Primary, Secondary, Ghost, OnNavy, Danger }

// przycisk z zaokragleniem, stanami najechania/wcisniecia i widocznym fokusem z klawiatury
class Btn : Control
{
    public BtnKind Kind = BtnKind.Secondary;
    public string Glyph;          // znak z czcionki Segoe MDL2 Assets (opcjonalnie)
    bool hover, down;

    public Btn(string text, BtnKind kind = BtnKind.Secondary)
    {
        Text = text; Kind = kind;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Font = Theme.BodyBold;
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = Theme.P(36);
        AutoWidth();
    }

    public void AutoWidth()
    {
        using (var g = CreateGraphics())
            Width = (int)g.MeasureString(Text, Font).Width + Theme.P(Glyph != null ? 52 : 32);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Focus(); Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        var r = new Rectangle(1, 1, Width - 3, Height - 3);
        Color fill, fg, border;
        switch (Kind)
        {
            case BtnKind.Primary: fill = down ? Theme.RouteDark : hover ? Theme.Mix(Theme.Route, Color.White, 0.08f) : Theme.Route; fg = Color.White; border = fill; break;
            case BtnKind.Danger: fill = down ? Theme.Mix(Theme.Bad, Color.Black, 0.15f) : Theme.Bad; fg = Color.White; border = fill; break;
            case BtnKind.OnNavy: fill = hover ? Theme.Mix(Theme.NavyLight, Color.White, 0.08f) : Theme.NavyLight; fg = Color.White; border = Theme.Mix(Theme.NavyLight, Color.White, 0.15f); break;
            case BtnKind.Ghost: fill = hover ? Theme.Mix(Theme.Route, Color.White, 0.9f) : Color.Transparent; fg = Theme.Route; border = Color.Transparent; break;
            default: fill = down ? Theme.Mix(Theme.Line, Color.White, 0.3f) : hover ? Theme.Mix(Theme.Bg, Color.White, 0.4f) : Color.White; fg = Theme.Ink; border = hover ? Theme.Mix(Theme.Line, Theme.Ink, 0.2f) : Theme.Line; break;
        }
        if (!Enabled) { fill = Kind == BtnKind.Ghost ? Color.Transparent : Theme.Mix(fill, Theme.Bg, 0.6f); fg = Theme.Idle; border = Theme.Line; }
        using (var path = Theme.Round(r, Theme.P(8)))
        {
            if (fill.A > 0) using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (border.A > 0) using (var p = new Pen(border)) g.DrawPath(p, path);
        }
        if (Focused && ShowFocusCues)
            using (var path = Theme.Round(new Rectangle(3, 3, Width - 7, Height - 7), Theme.P(6)))
            using (var p = new Pen(Kind == BtnKind.Primary || Kind == BtnKind.OnNavy || Kind == BtnKind.Danger ? Color.White : Theme.Route, 1.5f) { DashStyle = DashStyle.Dot })
                g.DrawPath(p, path);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var tr = new RectangleF(0, 0, Width, Height);
        using (var b = new SolidBrush(fg))
        {
            if (Glyph != null)
            {
                using (var gf = new Font("Segoe MDL2 Assets", 10f))
                {
                    float tw = g.MeasureString(Text, Font).Width, total = tw + Theme.P(22);
                    float x0 = (Width - total) / 2;
                    g.DrawString(Glyph, gf, b, new RectangleF(x0, 0, Theme.P(18), Height), sf);
                    g.DrawString(Text, Font, b, new RectangleF(x0 + Theme.P(22), 0, tw + 4, Height), new StringFormat { LineAlignment = StringAlignment.Center });
                }
            }
            else g.DrawString(Text, Font, b, tr, sf);
        }
    }
}

// pozycja w panelu bocznym
class NavItem : Control
{
    public string Glyph; public bool Selected; bool hover;
    public NavItem(string text, string glyph)
    {
        Text = text; Glyph = glyph;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Height = Theme.P(44); Cursor = Cursors.Hand; TabStop = true; Font = Theme.Text(10f);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        g.Clear(Theme.Navy);
        var r = new Rectangle(Theme.P(10), 2, Width - Theme.P(20), Height - 4);
        if (Selected || hover)
            using (var path = Theme.Round(r, Theme.P(8)))
            using (var b = new SolidBrush(Selected ? Theme.NavyLight : Theme.Mix(Theme.Navy, Theme.NavyLight, 0.5f))) g.FillPath(b, path);
        if (Selected)   // znacznik jak pas na drodze
            using (var b = new SolidBrush(Theme.Amber)) g.FillRectangle(b, Theme.P(10), r.Y + Theme.P(10), Theme.P(3), r.Height - Theme.P(20));
        if (Focused && ShowFocusCues)
            using (var path = Theme.Round(Rectangle.Inflate(r, -2, -2), Theme.P(7)))
            using (var p = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dot }) g.DrawPath(p, path);
        Color fg = Selected ? Color.White : Theme.NavyText;
        using (var b = new SolidBrush(fg))
        using (var gf = new Font("Segoe MDL2 Assets", 12f))
        {
            var sf = new StringFormat { LineAlignment = StringAlignment.Center };
            g.DrawString(Glyph, gf, b, new RectangleF(Theme.P(26), 0, Theme.P(24), Height), sf);
            g.DrawString(Text, Selected ? Theme.Text(10f, FontStyle.Bold) : Font, b, new RectangleF(Theme.P(56), 0, Width - Theme.P(60), Height), sf);
        }
    }
}

// przelacznik wl./wyl.
class Switch : Control
{
    bool on; public event EventHandler CheckedChanged;
    public bool Checked { get { return on; } set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); } }
    public Switch(string text, bool value)
    {
        Text = text; on = value;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent; Font = Theme.Body; Cursor = Cursors.Hand; TabStop = true;
        Height = Theme.P(30);
        using (var g = CreateGraphics()) Width = Theme.P(56) + (int)g.MeasureString(text, Font).Width;
    }
    protected override void OnClick(EventArgs e) { Checked = !Checked; Focus(); base.OnClick(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        int h = Theme.P(20), w = Theme.P(38), y = (Height - h) / 2;
        var r = new Rectangle(1, y, w, h);
        using (var path = Theme.Round(r, h / 2))
        {
            using (var b = new SolidBrush(on ? Theme.Route : Theme.Mix(Theme.Line, Theme.Idle, 0.3f))) g.FillPath(b, path);
            if (Focused && ShowFocusCues) using (var p = new Pen(Theme.Ink, 1.5f) { DashStyle = DashStyle.Dot }) g.DrawPath(p, path);
        }
        int k = h - Theme.P(6);
        g.FillEllipse(Brushes.White, on ? r.Right - k - Theme.P(3) : r.X + Theme.P(3), y + Theme.P(3), k, k);
        using (var b = new SolidBrush(Theme.Ink))
            g.DrawString(Text, Font, b, new RectangleF(w + Theme.P(12), 0, Width - w - Theme.P(12), Height), new StringFormat { LineAlignment = StringAlignment.Center });
    }
}

// wybor jednej z kilku opcji (zamiast radiobuttonow)
class Segmented : Control
{
    public readonly List<string> Items = new List<string>();
    int sel; public event EventHandler SelectedChanged;
    public int Selected { get { return sel; } set { if (sel == value) return; sel = value; Invalidate(); if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty); } }
    public Segmented(params string[] items)
    {
        Items.AddRange(items);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent; Font = Theme.Body; Height = Theme.P(38); Cursor = Cursors.Hand; TabStop = true;
    }
    Rectangle Cell(int i) { int w = (Width - 2) / Items.Count; return new Rectangle(1 + i * w, 1, w, Height - 3); }
    protected override void OnMouseDown(MouseEventArgs e) { for (int i = 0; i < Items.Count; i++) if (Cell(i).Contains(e.Location)) Selected = i; Focus(); base.OnMouseDown(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left && sel > 0) Selected = sel - 1;
        if (e.KeyCode == Keys.Right && sel < Items.Count - 1) Selected = sel + 1;
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        var all = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = Theme.Round(all, Theme.P(9))) { using (var b = new SolidBrush(Theme.Mix(Theme.Bg, Theme.Line, 0.4f))) g.FillPath(b, path); }
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        for (int i = 0; i < Items.Count; i++)
        {
            Rectangle c = Rectangle.Inflate(Cell(i), -Theme.P(3), -Theme.P(3));
            if (i == sel)
                using (var path = Theme.Round(c, Theme.P(7)))
                {
                    g.FillPath(Brushes.White, path);
                    using (var p = new Pen(Theme.Line)) g.DrawPath(p, path);
                    if (Focused && ShowFocusCues) using (var p = new Pen(Theme.Route, 1.5f) { DashStyle = DashStyle.Dot }) g.DrawPath(p, path);
                }
            using (var b = new SolidBrush(i == sel ? Theme.Ink : Theme.Muted))
                g.DrawString(Items[i], i == sel ? Theme.BodyBold : Font, b, c, sf);
        }
    }
}

// stan polaczenia narysowany jak trasa: ETS2 -> komputer -> nawigacja
class RouteStatus : Control
{
    public class Stop { public string Name, State; public Color Dot; public bool Live; }
    public readonly Stop[] Stops = { new Stop(), new Stop(), new Stop() };
    public RouteStatus()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = Theme.P(118);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        g.Clear(Theme.Navy);
        int pad = Theme.P(110), y = Theme.P(40);
        int n = Stops.Length;
        float step = (Width - 2f * pad) / (n - 1);
        // odcinki: niebieska trasa z biala obwodka, gdy oba konce zyja, inaczej szara przerywana
        for (int i = 0; i < n - 1; i++)
        {
            float x1 = pad + i * step, x2 = pad + (i + 1) * step;
            bool live = Stops[i].Live && Stops[i + 1].Live;
            if (live)
            {
                using (var p = new Pen(Color.FromArgb(0xE8, 0xEF, 0xFF), Theme.P(10))) g.DrawLine(p, x1, y, x2, y);
                using (var p = new Pen(Theme.Route, Theme.P(6))) g.DrawLine(p, x1, y, x2, y);
            }
            else using (var p = new Pen(Theme.Mix(Theme.Navy, Theme.Idle, 0.5f), Theme.P(3)) { DashStyle = DashStyle.Dash }) g.DrawLine(p, x1, y, x2, y);
        }
        var sf = new StringFormat { Alignment = StringAlignment.Center };
        for (int i = 0; i < n; i++)
        {
            float x = pad + i * step; Stop s = Stops[i];
            int r = Theme.P(11);
            using (var b = new SolidBrush(Theme.Navy)) g.FillEllipse(b, x - r - 3, y - r - 3, 2 * r + 6, 2 * r + 6);
            using (var b = new SolidBrush(s.Dot)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            using (var p = new Pen(Color.White, Theme.P(2))) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
            g.DrawString(s.Name ?? "", Theme.H2, Brushes.White, new RectangleF(x - step / 2, y + Theme.P(20), step, Theme.P(26)), sf);
            using (var b = new SolidBrush(Theme.NavyText))
                g.DrawString(s.State ?? "", Theme.Body, b, new RectangleF(x - step / 2, y + Theme.P(46), step, Theme.P(40)), sf);
        }
    }
}

// dziennik: lista z czasem, zrodlem i tekstem (bez migania przy dopisywaniu)
class LogView : ListBox
{
    public LogView()
    {
        DrawMode = DrawMode.OwnerDrawFixed; BorderStyle = BorderStyle.None; IntegralHeight = false;
        ItemHeight = Theme.P(22); BackColor = Theme.Surface; Font = Theme.Body;
        SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
    }
    public void AddLines(IList<string[]> lines)   // [czas, zrodlo, tekst]
    {
        bool atEnd = TopIndex + ClientSize.Height / ItemHeight >= Items.Count - 1;
        BeginUpdate();
        foreach (var l in lines) Items.Add(l);
        while (Items.Count > 3000) Items.RemoveAt(0);
        if (atEnd) TopIndex = Math.Max(0, Items.Count - ClientSize.Height / ItemHeight);
        EndUpdate();
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var l = (string[])Items[e.Index];
        Graphics g = e.Graphics;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(sel ? Theme.Mix(Theme.Route, Color.White, 0.88f) : Theme.Surface)) g.FillRectangle(b, e.Bounds);
        int x = e.Bounds.X + Theme.P(14);
        var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using (var b = new SolidBrush(Theme.Idle)) g.DrawString(l[0], Theme.Mono, b, new RectangleF(x, e.Bounds.Y, Theme.P(70), e.Bounds.Height), sf);
        Color src = l[1] == "serwer" ? Theme.Route : l[1] == "agent" ? Theme.Ok : l[1] == "wgrywanie" ? Theme.Amber : Theme.Muted;
        bool err = l[2].StartsWith("BLAD") || l[2].IndexOf(Lang.T("log.error").Split('{')[0].Trim().TrimEnd(':'), StringComparison.OrdinalIgnoreCase) >= 0;
        string srcName = Lang.T("src." + l[1]);
        if (srcName.StartsWith("src.")) srcName = l[1];
        using (var b = new SolidBrush(src)) g.DrawString(srcName, Theme.Small, b, new RectangleF(x + Theme.P(72), e.Bounds.Y, Theme.P(86), e.Bounds.Height), sf);
        using (var b = new SolidBrush(err ? Theme.Bad : Theme.Ink))
            g.DrawString(l[2], Theme.Body, b, new RectangleF(x + Theme.P(160), e.Bounds.Y, e.Bounds.Width - x - Theme.P(170), e.Bounds.Height), sf);
    }
}

// wiersz listy kontrolnej: kropka stanu, tytul, opis, przyciski po prawej
class CheckRow : Panel
{
    public string Title, Detail; public Color Dot = Theme.Idle;
    readonly FlowLayoutPanel actions;
    public CheckRow()
    {
        DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Surface;
        actions = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Theme.Surface, Padding = new Padding(0, Theme.P(14), Theme.P(14), 0), AutoSize = true };
        Controls.Add(actions);
        // kreska oddzielajaca wiersze: dokowana jako pierwsza, wiec biegnie pod przyciskami na cala szerokosc
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line });
    }
    public Btn AddAction(string text, BtnKind kind, Action click)
    {
        var b = new Btn(text, kind); b.Click += (s, e) => click(); b.Margin = new Padding(Theme.P(6), 0, 0, 0);
        actions.Controls.Add(b);
        return b;
    }
    public void Fit(int width)
    {
        Width = width;
        using (var g = CreateGraphics())
        {
            int textW = Math.Max(Theme.P(200), width - actions.PreferredSize.Width - Theme.P(70));
            float h = g.MeasureString(Detail ?? "", Theme.Body, textW).Height;
            Height = Math.Max(Theme.P(64), (int)h + Theme.P(48));
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; Theme.Smooth(g);
        int r = Theme.P(6);
        using (var b = new SolidBrush(Dot)) g.FillEllipse(b, Theme.P(20), Theme.P(21), 2 * r, 2 * r);
        int x = Theme.P(44), w = Width - actions.Width - x - Theme.P(10);
        using (var b = new SolidBrush(Theme.Ink)) g.DrawString(Title ?? "", Theme.H3, b, x, Theme.P(14));
        using (var b = new SolidBrush(Theme.Muted)) g.DrawString(Detail ?? "", Theme.Body, b, new RectangleF(x, Theme.P(36), w, Height - Theme.P(36)));
    }
}
