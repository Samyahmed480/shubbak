using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

// Custom-drawn inputs so the builder does not look like default Windows controls:
// SkinCombo (drop-down), SkinSpin (number box with arrows) and SkinFrame (rounded
// frame drawn behind every TextBox). All share one palette with hover and focus states.
internal static class SkinKit
{
    public static readonly Color Fill = Color.FromArgb(7, 18, 32);
    public static readonly Color FillHover = Color.FromArgb(10, 25, 44);
    public static readonly Color FillFocus = Color.FromArgb(9, 24, 42);
    public static readonly Color Border = Color.FromArgb(34, 64, 100);
    public static readonly Color BorderHover = Color.FromArgb(62, 112, 163);
    public static readonly Color BorderFocus = Theme.Blue;
    public static readonly Color Arrow = Color.FromArgb(147, 169, 199);

    public static GraphicsPath Round(Rectangle r, int rad)
    {
        GraphicsPath p = new GraphicsPath();
        int d = Math.Max(2, rad * 2);
        if (d > r.Height) d = r.Height;
        if (d > r.Width) d = r.Width;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Back(Control c) { Control p = c.Parent; while (p != null && p.BackColor.A < 255) p = p.Parent; return p != null ? p.BackColor : Theme.Card; }

    public static void Box(Graphics g, Control c, bool hover, bool focus)
    {
        g.Clear(Back(c));
        Rectangle r = c.ClientRectangle;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle rr = new Rectangle(r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
        using (GraphicsPath p = Round(rr, 7))
        {
            using (SolidBrush b = new SolidBrush(focus ? FillFocus : hover ? FillHover : Fill)) g.FillPath(b, p);
            if (focus)
            {
                Rectangle gr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
                using (GraphicsPath gp = Round(gr, 8))
                using (Pen glow = new Pen(Color.FromArgb(50, Theme.Blue), 2f)) g.DrawPath(glow, gp);
            }
            using (Pen pen = new Pen(focus ? BorderFocus : hover ? BorderHover : Border, 1f)) g.DrawPath(pen, p);
        }
    }

    public static void Chevron(Graphics g, Rectangle r, bool up, Color c)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        Point[] pts = up
            ? new[] { new Point(cx - 4, cy + 2), new Point(cx, cy - 2), new Point(cx + 4, cy + 2) }
            : new[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) };
        using (Pen p = new Pen(c, 1.8f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.DrawLines(p, pts); }
    }

    private static readonly HashSet<TextBox> Framed = new HashSet<TextBox>();

    // Adds a rounded frame behind every TextBox below root.
    public static void Apply(Control root)
    {
        List<TextBox> all = new List<TextBox>();
        Collect(root, all);
        foreach (TextBox t in all) { if (t.Parent != null && Framed.Add(t)) new SkinFrame(t); }
    }

    private static void Collect(Control c, List<TextBox> all)
    {
        foreach (Control k in c.Controls)
        {
            TextBox t = k as TextBox;
            if (t != null) all.Add(t);
            Collect(k, all);
        }
    }
}

internal sealed class SkinFrame : Control
{
    private readonly TextBox tb;
    private bool hover, focus;
    private Color origBack;

    public SkinFrame(TextBox box)
    {
        tb = box;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, false);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        TabStop = false;
        tb.BorderStyle = BorderStyle.None;
        origBack = tb.BackColor;
        tb.BackColor = SkinKit.Fill;
        tb.LocationChanged += Sync; tb.SizeChanged += Sync; tb.VisibleChanged += Sync; tb.ParentChanged += Reparent; tb.EnabledChanged += Sync;
        tb.GotFocus += delegate { focus = true; tb.BackColor = SkinKit.FillFocus; Invalidate(); };
        tb.LostFocus += delegate { focus = false; tb.BackColor = SkinKit.Fill; Invalidate(); };
        tb.MouseEnter += delegate { hover = true; Invalidate(); };
        tb.MouseLeave += delegate { hover = false; Invalidate(); };
        Reparent(null, EventArgs.Empty);
    }

    private void Reparent(object s, EventArgs e)
    {
        if (tb.Parent == null) return;
        if (Parent != tb.Parent)
        {
            tb.Parent.Controls.Add(this);
        }
        try { tb.Parent.Controls.SetChildIndex(this, tb.Parent.Controls.GetChildIndex(tb) + 1); } catch { }
        Sync(null, EventArgs.Empty);
    }

    private void Sync(object s, EventArgs e)
    {
        if (tb.Parent == null) return;
        Rectangle b = tb.Bounds;
        int padX = 7, padTop = 5, padBot = 6;
        if (tb.Multiline) { padTop = 6; padBot = 6; }
        Bounds = new Rectangle(b.X - padX, b.Y - padTop, b.Width + padX * 2, b.Height + padTop + padBot);
        Visible = tb.Visible;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        SkinKit.Box(e.Graphics, this, hover, focus);
    }
}

internal sealed class SkinPopup : Form
{
    private readonly SkinCombo owner;
    private int hot = -1;
    private const int RowH = 30;

    private sealed class Filter : IMessageFilter
    {
        public SkinPopup P;
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0xA1 || m.Msg == 0x20A)
            {
                Control c = Control.FromHandle(m.HWnd);
                if (c != P) P.Close();
            }
            return false;
        }
    }
    private readonly Filter filter;

    public SkinPopup(SkinCombo o)
    {
        owner = o;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(9, 22, 40);
        DoubleBuffered = true;
        int h = o.Items.Count * RowH + 10;
        Size = new Size(o.Width, h);
        Point p = o.PointToScreen(new Point(0, o.Height + 2));
        Rectangle wa = Screen.FromControl(o).WorkingArea;
        if (p.Y + h > wa.Bottom) p = o.PointToScreen(new Point(0, -h - 2));
        Location = p;
        hot = o.SelectedIndex;
        using (GraphicsPath gp = SkinKit.Round(new Rectangle(0, 0, Width, Height), 9)) Region = new Region(gp);
        filter = new Filter(); filter.P = this;
        Application.AddMessageFilter(filter);
    }

    protected override bool ShowWithoutActivation { get { return false; } }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Application.RemoveMessageFilter(filter);
        owner.PopupClosed();
        base.OnFormClosed(e);
    }

    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); try { Close(); } catch { } }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = (e.Y - 5) / RowH;
        if (i < 0 || i >= owner.Items.Count) i = -1;
        if (i != hot) { hot = i; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int i = (e.Y - 5) / RowH;
        if (i >= 0 && i < owner.Items.Count) { owner.SelectedIndex = i; Close(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.KeyCode == Keys.Down) { hot = Math.Min(owner.Items.Count - 1, hot + 1); Invalidate(); }
        else if (e.KeyCode == Keys.Up) { hot = Math.Max(0, hot - 1); Invalidate(); }
        else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { if (hot >= 0) owner.SelectedIndex = hot; Close(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath gp = SkinKit.Round(new Rectangle(0, 0, Width - 1, Height - 1), 9))
        using (Pen pen = new Pen(SkinKit.BorderHover, 1f)) g.DrawPath(pen, gp);
        bool rtl = owner.RightToLeft == RightToLeft.Yes;
        for (int i = 0; i < owner.Items.Count; i++)
        {
            Rectangle r = new Rectangle(5, 5 + i * RowH, Width - 10, RowH - 2);
            bool sel = i == owner.SelectedIndex;
            if (i == hot)
                using (GraphicsPath rp = SkinKit.Round(r, 6)) using (SolidBrush b = new SolidBrush(Color.FromArgb(24, 58, 96))) g.FillPath(b, rp);
            TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            Rectangle tr = new Rectangle(r.X + 26, r.Y, r.Width - 52, r.Height);
            TextRenderer.DrawText(g, owner.Items[i].ToString(), owner.Font, tr, sel ? Theme.BlueLight : Theme.Text, f);
            if (sel)
            {
                int cx = rtl ? r.X + 14 : r.Right - 14, cy = r.Y + r.Height / 2;
                using (Pen p = new Pen(Theme.Blue, 2f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawLines(p, new[] { new Point(cx - 4, cy), new Point(cx - 1, cy + 3), new Point(cx + 4, cy - 3) }); }
            }
        }
    }
}

internal sealed class SkinCombo : Control
{
    public readonly List<object> Items = new List<object>();
    private int sel = -1;
    private bool hover, open;
    private DateTime closedAt = DateTime.MinValue;
    public event EventHandler SelectedIndexChanged;

    public SkinCombo()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        TabStop = true;
        Font = Theme.F(9.5f, FontStyle.Regular);
        Cursor = Cursors.Hand;
        Height = 28;
    }

    protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified s)
    {
        base.SetBoundsCore(x, y, w, Math.Max(h, 28), s);
    }

    public int SelectedIndex
    {
        get { return sel; }
        set
        {
            int v = Items.Count == 0 ? -1 : Math.Max(-1, Math.Min(Items.Count - 1, value));
            if (v == sel) return;
            sel = v; Invalidate();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }
    }

    public override string Text { get { return sel >= 0 && sel < Items.Count ? Items[sel].ToString() : ""; } set { } }

    internal void PopupClosed() { open = false; closedAt = DateTime.UtcNow; Invalidate(); }

    private void Toggle()
    {
        if (open || (DateTime.UtcNow - closedAt).TotalMilliseconds < 250 || Items.Count == 0) return;
        open = true; Invalidate();
        SkinPopup p = new SkinPopup(this);
        Form f = FindForm();
        if (f != null) p.Show(f); else p.Show();
        p.Focus();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Toggle(); base.OnMouseDown(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down && e.Alt) Toggle();
        else if (e.KeyCode == Keys.Down) SelectedIndex = sel + 1;
        else if (e.KeyCode == Keys.Up) SelectedIndex = sel - 1;
        else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.F4 || e.KeyCode == Keys.Enter) Toggle();
        base.OnKeyDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Focused && !open) SelectedIndex = sel + (e.Delta < 0 ? 1 : -1);
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        SkinKit.Box(g, this, hover || open, Focused || open);
        bool rtl = RightToLeft == RightToLeft.Yes;
        int ax = rtl ? 18 : Width - 18;
        SkinKit.Chevron(g, new Rectangle(ax - 8, 0, 16, Height), !open ? false : true, open ? Theme.Blue : SkinKit.Arrow);
        Rectangle tr = rtl ? new Rectangle(34, 0, Width - 46, Height) : new Rectangle(12, 0, Width - 46, Height);
        TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
        TextRenderer.DrawText(g, Text, Font, tr, Theme.Text, f);
    }
}

internal sealed class SkinSpin : Control
{
    private decimal min = 0, max = 100, val = 0;
    private bool hover, editing;
    private string buf = "";
    private int pressed;          // 1 up, -1 down
    private int hotPart;          // 1 up, -1 down
    private readonly Timer rep = new Timer();
    public event EventHandler ValueChanged;
    private const int BtnW = 26;

    public SkinSpin()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Theme.F(10f, FontStyle.Regular);
        Height = 28;
        rep.Interval = 400;
        rep.Tick += delegate { rep.Interval = 70; Step(pressed); };
    }

    protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified s)
    {
        base.SetBoundsCore(x, y, w, Math.Max(h, 28), s);
    }

    public decimal Minimum { get { return min; } set { min = value; if (val < min) Value = min; Invalidate(); } }
    public decimal Maximum { get { return max; } set { max = value; if (val > max) Value = max; Invalidate(); } }
    public decimal Value
    {
        get { return val; }
        set
        {
            decimal v = Math.Max(min, Math.Min(max, value));
            if (v == val) { Invalidate(); return; }
            val = v; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }
    public override string Text { get { return val.ToString(); } set { decimal d; if (decimal.TryParse(value, out d)) Value = d; } }

    private void Step(int dir) { Commit(); Value = val + dir; }

    private void Commit()
    {
        if (!editing) return;
        editing = false;
        decimal d;
        if (decimal.TryParse(buf, out d)) Value = d;
        buf = ""; Invalidate();
    }

    private Rectangle UpRect { get { return new Rectangle(0, 0, BtnW, Height / 2); } }
    private Rectangle DownRect { get { return new Rectangle(0, Height / 2, BtnW, Height - Height / 2); } }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; hotPart = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Commit(); Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = UpRect.Contains(e.Location) ? 1 : DownRect.Contains(e.Location) ? -1 : 0;
        if (h != hotPart) { hotPart = h; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        int h = UpRect.Contains(e.Location) ? 1 : DownRect.Contains(e.Location) ? -1 : 0;
        if (h != 0) { pressed = h; Step(h); rep.Interval = 400; rep.Start(); }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e) { rep.Stop(); pressed = 0; base.OnMouseUp(e); }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Focused) Step(e.Delta > 0 ? 1 : -1);
        base.OnMouseWheel(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) Step(1);
        else if (e.KeyCode == Keys.Down) Step(-1);
        else if (e.KeyCode == Keys.Enter) Commit();
        else if (e.KeyCode == Keys.Back && editing && buf.Length > 0) { buf = buf.Substring(0, buf.Length - 1); Invalidate(); }
        base.OnKeyDown(e);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (e.KeyChar >= '0' && e.KeyChar <= '9')
        {
            if (!editing) { editing = true; buf = ""; }
            if (buf.Length < 6) buf += e.KeyChar;
            Invalidate();
            e.Handled = true;
        }
        base.OnKeyPress(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        SkinKit.Box(g, this, hover, Focused);
        // arrow column on the left, split by a hairline
        using (Pen sep = new Pen(SkinKit.Border, 1f)) g.DrawLine(sep, BtnW, 6, BtnW, Height - 7);
        if (hotPart != 0)
        {
            Rectangle hr = hotPart == 1 ? UpRect : DownRect;
            hr.Inflate(-4, -2);
            using (GraphicsPath hp = SkinKit.Round(hr, 5)) using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 41, 163, 255))) g.FillPath(b, hp);
        }
        SkinKit.Chevron(g, UpRect, true, hotPart == 1 ? Theme.Blue : SkinKit.Arrow);
        SkinKit.Chevron(g, DownRect, false, hotPart == -1 ? Theme.Blue : SkinKit.Arrow);
        string t = editing ? buf : val.ToString();
        Rectangle tr = new Rectangle(BtnW + 4, 0, Width - BtnW - 10, Height);
        TextRenderer.DrawText(g, t, Font, tr, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
        if (editing && Focused)
        {
            Size sz = TextRenderer.MeasureText(g, buf.Length == 0 ? " " : buf, Font, new Size(200, 30), TextFormatFlags.NoPadding);
            int cx = tr.X + tr.Width / 2 + sz.Width / 2 + 2;
            using (Pen cp = new Pen(Theme.Blue, 1f)) g.DrawLine(cp, cx, Height / 2 - 8, cx, Height / 2 + 8);
        }
    }

    protected override void Dispose(bool disposing) { if (disposing) rep.Dispose(); base.Dispose(disposing); }
}

internal static class SkinToggle
{
    public static void Paint(Graphics g, Control c, bool radio, bool on, bool hover, bool focus, string text)
    {
        g.Clear(SkinKit.Back(c));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool rtl = c.RightToLeft == RightToLeft.Yes;
        int sz = 18;
        Rectangle box = new Rectangle(rtl ? c.Width - sz - 1 : 1, (c.Height - sz) / 2, sz, sz);
        Rectangle bb = new Rectangle(box.X, box.Y, sz - 1, sz - 1);
        Color border = on ? Theme.Blue : (hover ? SkinKit.BorderHover : Color.FromArgb(52, 88, 128));
        if (focus) using (Pen gl = new Pen(Color.FromArgb(70, Theme.Blue), 3f)) { if (radio) g.DrawEllipse(gl, bb); else using (GraphicsPath gp = SkinKit.Round(bb, 6)) g.DrawPath(gl, gp); }
        using (SolidBrush fb = new SolidBrush(on ? Color.FromArgb(18, 70, 118) : SkinKit.Fill))
        using (Pen bp = new Pen(border, 1.4f))
        {
            if (radio) { g.FillEllipse(fb, bb); g.DrawEllipse(bp, bb); }
            else using (GraphicsPath gp = SkinKit.Round(bb, 5)) { g.FillPath(fb, gp); g.DrawPath(bp, gp); }
        }
        if (on)
        {
            if (radio)
            {
                Rectangle dot = new Rectangle(bb.X + 5, bb.Y + 5, bb.Width - 10, bb.Height - 10);
                using (SolidBrush db = new SolidBrush(Theme.Blue)) g.FillEllipse(db, dot);
            }
            else
            {
                using (Pen cp = new Pen(Theme.Blue, 2.2f)) { cp.StartCap = LineCap.Round; cp.EndCap = LineCap.Round; cp.LineJoin = LineJoin.Round; g.DrawLines(cp, new[] { new Point(bb.X + 4, bb.Y + 9), new Point(bb.X + 7, bb.Y + 12), new Point(bb.X + 13, bb.Y + 5) }); }
            }
        }
        Rectangle tr = rtl ? new Rectangle(0, 0, c.Width - sz - 8, c.Height) : new Rectangle(sz + 8, 0, c.Width - sz - 8, c.Height);
        TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
        TextRenderer.DrawText(g, text, c.Font, tr, c.Enabled ? c.ForeColor : Theme.Muted, f);
    }
}

internal sealed class SkinCheck : CheckBox
{
    private bool hover;
    public SkinCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e) { SkinToggle.Paint(e.Graphics, this, false, Checked, hover, Focused && ShowFocusCues, Text); }
}

internal sealed class SkinRadio : RadioButton
{
    private bool hover;
    public SkinRadio()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e) { SkinToggle.Paint(e.Graphics, this, true, Checked, hover, Focused && ShowFocusCues, Text); }
}

// Thin dark scrollbar drawn by the program (replaces the default Windows one).
internal sealed class SkinScroll : Control
{
    private int maxScroll, pos, page;
    private bool hover, drag;
    private int dragOff;
    public event EventHandler Scrolled;

    public SkinScroll()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Width = 12; Cursor = Cursors.Default; TabStop = false;
    }

    public int Position { get { return pos; } set { int v = Math.Max(0, Math.Min(maxScroll, value)); if (v == pos) return; pos = v; Invalidate(); if (Scrolled != null) Scrolled(this, EventArgs.Empty); } }
    public void SetRange(int max, int pageSize)
    {
        maxScroll = Math.Max(0, max); page = Math.Max(1, pageSize);
        if (pos > maxScroll) { pos = maxScroll; if (Scrolled != null) Scrolled(this, EventArgs.Empty); }
        Visible = maxScroll > 0; Invalidate();
    }

    private Rectangle Thumb()
    {
        int track = Height - 8;
        int th = Math.Max(36, (int)((long)track * page / (page + maxScroll)));
        int ty = 4 + (maxScroll == 0 ? 0 : (int)((long)(track - th) * pos / maxScroll));
        return new Rectangle(2, ty, Width - 4, th);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent != null ? SkinKit.Back(this) : Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle tr = new Rectangle(Width / 2 - 2, 4, 4, Height - 8);
        using (GraphicsPath p = SkinKit.Round(tr, 2)) using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 40, 66))) g.FillPath(b, p);
        Rectangle t = Thumb(); t.Inflate(-2, 0);
        using (GraphicsPath p = SkinKit.Round(t, 4)) using (SolidBrush b = new SolidBrush(drag ? Theme.Blue : hover ? Color.FromArgb(88, 140, 190) : Color.FromArgb(52, 88, 128))) g.FillPath(b, p);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Rectangle t = Thumb();
        if (t.Contains(e.Location)) { drag = true; dragOff = e.Y - t.Y; Capture = true; }
        else Position = pos + (e.Y < t.Y ? -page : page);
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (drag)
        {
            int track = Height - 8; Rectangle t = Thumb();
            int range = Math.Max(1, track - t.Height);
            Position = (int)((long)(e.Y - dragOff - 4) * maxScroll / range);
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e) { drag = false; Capture = false; Invalidate(); base.OnMouseUp(e); }
}
