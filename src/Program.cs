using System;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Shubbak.Design;
using Shubbak.Hwid;

internal static class Program
{
    internal static int StartSection = 0;
    internal static int StartKind = 0;
    internal static bool Demo = false;

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--demo") Demo = true;
                    if (args[i] != null && args[i].StartsWith("--kind="))
                    {
                        int k;
                        if (int.TryParse(args[i].Substring(7), out k) && k >= 0 && k <= 2) StartKind = k;
                    }
                    if (args[i] != null && args[i].StartsWith("--section="))
                    {
                        int v;
                        if (int.TryParse(args[i].Substring(10), out v) && v >= 0 && v <= 5) StartSection = v;
                    }
                }
            }
        }
        catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
        {
            MessageBox.Show("حصلت مشكلة غير متوقعة: " + e.Exception.Message + "\n\nالبرنامج هيكمل شغل عادي.",
                "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        Application.Run(new BuilderForm());
    }
}

// Code & Pixel palette: deep navy, bright blue, orange accent, white text.
internal static class Theme
{
    // Values live in shared/UiSpec.cs so the Ubuntu build paints the same colours.
    public static readonly Color Bg = Color.FromArgb(Palette.Bg);
    public static readonly Color BgGlow = Color.FromArgb(Palette.BgGlow);
    public static readonly Color Sidebar = Color.FromArgb(Palette.Sidebar);
    public static readonly Color Card = Color.FromArgb(Palette.Card);
    public static readonly Color CardBorder = Color.FromArgb(Palette.CardBorder);
    public static readonly Color Field = Color.FromArgb(Palette.Field);
    public static readonly Color Selected = Color.FromArgb(Palette.Selected);
    public static readonly Color Text = Color.FromArgb(Palette.Text);
    public static readonly Color Muted = Color.FromArgb(Palette.Muted);
    public static readonly Color Hint = Color.FromArgb(Palette.Hint);
    public static readonly Color Blue = Color.FromArgb(Palette.Blue);
    public static readonly Color BlueLight = Color.FromArgb(Palette.BlueLight);
    public static readonly Color Orange = Color.FromArgb(Palette.Orange);
    public static readonly Color Green = Color.FromArgb(Palette.Green);
    public static readonly Color Red = Color.FromArgb(Palette.Red);
    public static readonly Color OnBlue = Color.FromArgb(Palette.OnBlue);

    public static Font F(float size, FontStyle style) { return new Font(Fonts.WindowsUi, size, style); }
}

// Page background: navy with a soft top glow and a faint grid, like the ad.
internal sealed class BackdropPanel : Panel
{
    // Set while a file/folder is being dragged over the window, so the page itself
    // shows a big obvious "drop here" frame instead of looking inert.
    public bool DropHint;
    public string DropHintText = "أفلت هنا";

    public BackdropPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (SolidBrush b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, r);

            int glowH = Math.Min(260, r.Height);
            if (glowH > 4)
            {
                using (LinearGradientBrush glow = new LinearGradientBrush(
                    new Rectangle(0, 0, r.Width, glowH), Theme.BgGlow, Theme.Bg, LinearGradientMode.Vertical))
                {
                    g.FillRectangle(glow, 0, 0, r.Width, glowH);
                }
            }

            using (Pen grid = new Pen(Color.FromArgb(12, 24, 43)))
            {
                int step = 44;
                for (int x = 0; x < r.Width; x += step) g.DrawLine(grid, x, 0, x, r.Height);
                for (int y = 0; y < r.Height; y += step) g.DrawLine(grid, 0, y, r.Width, y);
            }

            if (DropHint && r.Width > 80 && r.Height > 80)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle box = new Rectangle(14, 14, r.Width - 29, r.Height - 29);
                using (GraphicsPath path = ImageLoader.RoundedRect(box, 16))
                using (Pen p = new Pen(Theme.Orange, 2f))
                {
                    p.DashStyle = DashStyle.Dash;
                    g.DrawPath(p, path);
                }
                using (Font f = Theme.F(13f, FontStyle.Bold))
                    TextRenderer.DrawText(g, DropHintText, f, box, Theme.Orange,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
        catch { }
        base.OnPaint(e);
    }
}

// Navy card with a soft border.
// Progress bar with a percentage inside it.
internal sealed class ProgBar : Control
{
    private int val;
    public ProgBar() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); Height = 22; BackColor = Color.Transparent; }
    public int Value { get { return val; } set { val = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (GraphicsPath tr = ImageLoader.RoundedRect(r, 8))
        {
            using (SolidBrush b = new SolidBrush(Theme.Field)) g.FillPath(b, tr);
            if (val > 0)
            {
                g.SetClip(tr);
                int w = Math.Max(14, (int)(r.Width * val / 100.0));
                using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(w, 2), r.Height + 1), Theme.Blue, Theme.BlueLight, 0f)) g.FillRectangle(lb, 0, 0, w, r.Height + 1);
                g.ResetClip();
            }
            using (Pen pen = new Pen(Theme.CardBorder)) g.DrawPath(pen, tr);
        }
        using (Font f = Theme.F(8.5f, FontStyle.Bold)) using (SolidBrush t = new SolidBrush(val > 48 ? Theme.OnBlue : Theme.Text))
        {
            StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
            g.DrawString(val + "%", f, t, new RectangleF(0, 0, Width, Height), sf);
        }
    }
}

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = Theme.Card;
        Padding = new Padding(16, 14, 16, 14);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        try
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width > 2 && r.Height > 2)
            {
                using (GraphicsPath path = ImageLoader.RoundedRect(r, 10))
                using (Pen pen = new Pen(Theme.CardBorder))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }
        catch { }
    }
}

// Small info bar with one RTL line of text (painted, so it never overflows its box).
internal sealed class NoteBar : Panel
{
    private readonly string text;
    private readonly Font font;

    public NoteBar(string text)
    {
        this.text = text ?? "";
        font = Theme.F(8.5f, FontStyle.Regular);
        BackColor = Color.FromArgb(12, 34, 58);
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ImageLoader.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (SolidBrush fill = new SolidBrush(BackColor))
                e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, text, font, new Rectangle(10, 0, Math.Max(10, Width - 20), Height), Theme.Muted,
                TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
        catch { }
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && font != null) { try { font.Dispose(); } catch { } }
        base.Dispose(disposing);
    }
}

// Sidebar footer: the credit name and phone, following the fields on the start-screen page.
internal sealed class CreditFooter : Panel
{
    private readonly Font nameFont;
    private readonly Font phoneFont;
    private string name = "";
    private string phone = "";

    public CreditFooter()
    {
        nameFont = Theme.F(8.25f, FontStyle.Bold);
        phoneFont = new Font("Consolas", 8.25f);
        BackColor = Theme.Sidebar;
        DoubleBuffered = true;
    }

    public void Set(string newName, string newPhone)
    {
        name = newName ?? "";
        phone = newPhone ?? "";
        try { Invalidate(); } catch { }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            TextRenderer.DrawText(e.Graphics, name, nameFont, new Rectangle(0, 6, Width, 20), Color.FromArgb(206, 222, 242),
                TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (phone.Length > 0)
            {
                TextRenderer.DrawText(e.Graphics, phone, phoneFont, new Rectangle(0, 26, Width, 20), Theme.Blue,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
        catch { }
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (nameFont != null) { try { nameFont.Dispose(); } catch { } }
            if (phoneFont != null) { try { phoneFont.Dispose(); } catch { } }
        }
        base.Dispose(disposing);
    }
}

// Small orange pill used next to section titles; measures its own text so nothing is clipped.
internal sealed class TagPill : Control
{
    private readonly string text;
    private readonly Font font;

    public TagPill(string text, int width)
    {
        this.text = text ?? "";
        font = Theme.F(8f, FontStyle.Bold);
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.Transparent;
        RightToLeft = RightToLeft.Yes;
        Size = new Size(Math.Max(48, width), 21);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ImageLoader.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 9))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(52, 24, 9)))
            using (Pen pen = new Pen(Color.FromArgb(120, Theme.Orange)))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, text, font, new Rectangle(0, 0, Width, Height), Color.FromArgb(255, 186, 140),
                TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
        catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && font != null) { try { font.Dispose(); } catch { } }
        base.Dispose(disposing);
    }
}

// Selectable option card (radio behavior inside a group).
internal sealed class OptionCard : Panel
{
    private readonly Label titleLabel;
    private readonly Label subLabel;
    private bool selected;
    public event EventHandler Chosen;

    public OptionCard(string title, string sub)
    {
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        titleLabel = new Label();
        titleLabel.Text = title;
        titleLabel.Font = Theme.F(9.75f, FontStyle.Bold);
        titleLabel.ForeColor = Theme.Text;
        titleLabel.AutoSize = true;
        titleLabel.RightToLeft = RightToLeft.Yes;
        titleLabel.BackColor = Color.Transparent;
        titleLabel.Location = new Point(12, 12);
        titleLabel.Click += ForwardClick;

        subLabel = new Label();
        subLabel.Text = sub;
        subLabel.Font = Theme.F(8.25f, FontStyle.Regular);
        subLabel.ForeColor = Theme.Hint;
        subLabel.RightToLeft = RightToLeft.Yes;
        subLabel.BackColor = Color.Transparent;
        subLabel.Location = new Point(12, 36);
        subLabel.Click += ForwardClick;

        Controls.Add(titleLabel);
        Controls.Add(subLabel);
        Resize += delegate { try { subLabel.Size = new Size(Math.Max(20, Width - 24), Math.Max(20, Height - 44)); } catch { } };
    }

    private void ForwardClick(object sender, EventArgs e) { OnClick(e); }

    public bool Selected
    {
        get { return selected; }
        set { selected = value; Invalidate(); }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        EventHandler h = Chosen;
        if (h != null) h(this, e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        try
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 4 || r.Height <= 4) return;
            using (GraphicsPath path = ImageLoader.RoundedRect(r, 9))
            {
                if (selected)
                {
                    using (SolidBrush fill = new SolidBrush(Theme.Selected)) g.FillPath(fill, path);
                    using (Pen pen = new Pen(Theme.Blue, 1.6f)) g.DrawPath(pen, path);
                }
                else
                {
                    using (SolidBrush fill = new SolidBrush(Theme.Card)) g.FillPath(fill, path);
                    using (Pen pen = new Pen(Theme.CardBorder)) g.DrawPath(pen, path);
                }
            }
            // radio circle, top-left (end side in RTL)
            Rectangle c = new Rectangle(Width - 27, 14, 15, 15);
            using (Pen pen = new Pen(selected ? Theme.Blue : Color.FromArgb(58, 86, 120), 2))
                g.DrawEllipse(pen, c);
            if (selected)
            {
                using (SolidBrush b = new SolidBrush(Theme.Blue))
                    g.FillEllipse(b, new Rectangle(Width - 23, 18, 7, 7));
            }
        }
        catch { }
    }
}

// Sidebar navigation item: number circle + label, active highlight, done check.
internal sealed class NavButton : Panel
{
    private readonly string label;
    private readonly int number;
    private bool active;
    private bool done;

    public NavButton(string text, int num)
    {
        label = text;
        number = num;
        Height = 40;
        Cursor = Cursors.Hand;
        BackColor = Theme.Sidebar;
        RightToLeft = RightToLeft.Yes;
    }

    public bool ActiveItem { get { return active; } set { active = value; Invalidate(); } }
    public bool Done { get { return done; } set { done = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        try
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle body = new Rectangle(6, 3, Width - 12, Height - 6);
            if (body.Width <= 4 || body.Height <= 4) return;

            if (active)
            {
                using (GraphicsPath path = ImageLoader.RoundedRect(body, 7))
                using (SolidBrush fill = new SolidBrush(Theme.Selected))
                    g.FillPath(fill, path);
                using (SolidBrush bar = new SolidBrush(Theme.Blue))
                    g.FillRectangle(bar, new Rectangle(Width - 9, 9, 3, Height - 18));
            }

            // number circle at the right (start side in RTL)
            int cx = Width - 26;
            Rectangle circle = new Rectangle(cx - 10, Height / 2 - 10, 20, 20);
            Color circleBorder = active ? Theme.Blue : Color.FromArgb(36, 64, 98);
            if (done && !active)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(13, 48, 38))) g.FillEllipse(b, circle);
                circleBorder = Color.FromArgb(30, 92, 68);
            }
            using (Pen pen = new Pen(circleBorder)) g.DrawEllipse(pen, circle);
            if (done && !active)
            {
                using (Pen cp = new Pen(Theme.Green, 2f))
                {
                    cp.StartCap = LineCap.Round; cp.EndCap = LineCap.Round;
                    g.DrawLines(cp, new PointF[] {
                        new PointF(circle.X + 5, circle.Y + 10),
                        new PointF(circle.X + 9, circle.Y + 14),
                        new PointF(circle.X + 15, circle.Y + 6) });
                }
            }
            else
            {
                string mark = number.ToString();
                using (Font f = new Font("Segoe UI", 8.25f))
                using (SolidBrush tb = new SolidBrush(active ? Theme.Blue : Theme.Hint))
                {
                    SizeF sz = g.MeasureString(mark, f);
                    g.DrawString(mark, f, tb, circle.X + (circle.Width - sz.Width) / 2, circle.Y + (circle.Height - sz.Height) / 2);
                }
            }

            using (Font f = new Font("Segoe UI", 9.75f, active ? FontStyle.Bold : FontStyle.Regular))
            {
                TextRenderer.DrawText(g, label, f, new Rectangle(10, 0, Math.Max(10, Width - 52), Height),
                    active ? Theme.Text : Theme.Muted,
                    TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
        catch { }
    }
}

// Mini live preview of the generated app's start screen.
internal sealed class SplashPreview : Panel
{
    private Image logo;        // not owned
    private Image fullImage;   // not owned
    private string mode = "logo";
    private string phone = "";
    private string credit = "برمجة وتطوير سامي أحمد";

    public SplashPreview()
    {
        Width = 190;
        Height = 230;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
    }

    public void SetState(Image newLogo, Image newFullImage, string newMode, string newPhone, string newCredit)
    {
        logo = newLogo;
        fullImage = newFullImage;
        mode = newMode ?? "logo";
        phone = newPhone ?? "";
        credit = newCredit ?? "";
        try { Invalidate(); } catch { }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        try
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 4 || r.Height <= 4) return;

            using (GraphicsPath path = ImageLoader.RoundedRect(r, 10))
            using (Pen pen = new Pen(Theme.CardBorder))
                g.DrawPath(pen, path);

            Rectangle area = new Rectangle(8, 8, Width - 16, Height - 46);
            if (area.Width <= 8 || area.Height <= 8) return;

            if (mode == "imag" && fullImage != null)
            {
                try { g.DrawImage(fullImage, area); }
                catch { using (SolidBrush b = new SolidBrush(Theme.Blue)) g.FillRectangle(b, area); }
                using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    g.FillRectangle(b, new Rectangle(area.X, area.Bottom - 34, area.Width, 34));
            }
            else
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(area, Color.FromArgb(9, 26, 47), Color.FromArgb(4, 12, 24), LinearGradientMode.Vertical))
                    g.FillRectangle(grad, area);
                using (SolidBrush bar = new SolidBrush(Theme.Blue))
                    g.FillRectangle(bar, new Rectangle(area.X, area.Y, area.Width, 3));
            }

            if (mode != "imag")
            {
                Image img = logo;
                if (img != null)
                {
                    int s = Math.Min(58, Math.Min(area.Width, area.Height) - 44);
                    if (s > 8)
                    {
                        int ix = area.X + (area.Width - s) / 2;
                        int iy = area.Y + Math.Max(10, (area.Height - s) / 2 - 26);
                        try { g.DrawImage(img, ix, iy, s, s); } catch { }
                    }
                }
            }

            int creditTop = area.Bottom - (phone.Length > 0 ? 34 : 22);
            using (Font f = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, credit, f, new Rectangle(area.X + 2, creditTop, area.Width - 4, 16),
                    Color.FromArgb(238, 245, 255),
                    TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            if (phone.Length > 0)
            {
                using (Font f = new Font("Consolas", 7.5f))
                {
                    TextRenderer.DrawText(g, phone, f, new Rectangle(area.X, creditTop + 16, area.Width, 14),
                        Theme.BlueLight,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                }
            }

            using (Font f = new Font("Segoe UI", 8.25f))
            {
                TextRenderer.DrawText(g, "معاينة شاشة البداية", f, new Rectangle(0, Height - 30, Width, 20), Theme.Hint,
                    TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine);
            }
        }
        catch { }
    }
}

internal sealed class BuilderForm : Form
{
    private enum LogoMode { BuiltIn, File, Link }
    private enum SplashMode { Logo, Image, Site }

    private readonly TextBox urlBox;
    private readonly TextBox creditBox;
    private readonly TextBox phoneBox;
    private readonly TextBox versionBox;
    private readonly Panel pageLic;
    private readonly NavButton navLic;
    private CheckBox licEnable, licDesk, licMenu, licUninst, embedBrowser, lanCheck;
    private NumericUpDown lanPortBox; private CheckBox lanAutoCheck; private TextBox lanPassBox;
    private CardPanel licCard, setCard;
    private Panel licHost; private SkinScroll licScrollBar;
    private Panel pageSrv; private NavButton navSrv; private Label sumServer; private Panel srvHost;
    private Panel buildHost; private SkinScroll buildScroll;
    private Panel wizBar; private Button wizNext, wizBack; private Label wizHint; private int curStep;
    private ProgBar progBar; private Label licNoteOffline, licAfterLabel, licNameLabel;
    private TextBox licAfterUrl, licAfterMsg, licAfterHtml;
    private RadioButton licRDays, licRDate, licRNone;
    private SkinSpin licDaysBox;
    private DateTimePicker licDatePick;
    private SkinCombo licAfterKind, licOutKind;
    private TextBox licSetupName;
    private TextBox licHwidBox;
    private ListBox licDevList;
    private Button licHwidRead, licAddBtn, licDelBtn, licSaveTool;
    // The "add a device" page: step 6 keeps one field, and this page is where numbers go in.
    private Panel devHost;
    private CardPanel devCard;
    private TextBox devBox;
    private Label devTitle, devHint;
    private Button devAddBtn, devReadBtn, devBackBtn;
    private CheckBox licBindCheck;
    private Label licHwidLabel;
    // Step 6 mode: a subscription (Hardware IDs) or a trial counted from the first open.
    private RadioButton licModeSub, licModeTrial;
    private SkinSpin trialDaysBox;
    private TextBox trialDevBox, trialPhoneBox, trialMsgBox;
    private Label trialDaysLabel, trialDevLabel, trialPhoneLabel, trialMsgLabel, trialNote;
    private Label trialWelcomeLabel, trialWelcomeSecsLabel, trialVideoLabel;
    private Label trialWelcomeTitleLabel, trialEndTitleLabel, trialWaLabel, trialWaMsgLabel;
    private TextBox trialWaBox, trialWaMsgBox;
    // Automatic backup presets for the customer app (empty = the customer is asked on first run).
    private Label bkFolderLabel, bkTimeLabel, bkKeepLabel;
    private SkinSpin bkKeepBox;
    private Label devMsgLabel;
    private TextBox devMsgBox;
    private Button deniedPreviewBtn;
    private TextBox bkFolderBox, bkTimeBox;
    private Button bkBrowseBtn;
    private TextBox trialWelcomeBox, trialVideoBox, trialWelcomeTitleBox, trialEndTitleBox;
    private SkinSpin trialWelcomeSecs;
    private RadioButton trialWelcomeOnce, trialWelcomeAlways;
    private Label trialWelcomeModeLabel;
    private Button trialPreviewBtn, trialWelcomePreviewBtn;

    private readonly Label versionHint;
    public const string ProgramVersion = "10.10.20";
    private readonly TextBox logoUrlBox;
    private readonly TextBox introUrlBox;
    private readonly SkinSpin secondsBox;

    private readonly OptionCard builtInCard;
    private readonly OptionCard fileCard;
    private readonly OptionCard linkCard;
    private readonly OptionCard splashLogoCard;
    private readonly OptionCard splashImageCard;
    private readonly OptionCard splashSiteCard;

    private readonly Label builtInHint;
    private readonly Panel fileChip;
    private readonly PictureBox fileThumb;
    private readonly Label fileNameLabel;
    private readonly Label fileDimsLabel;
    private readonly Button changeLogoButton;
    private readonly Button editLogoButton;
    private readonly Button fetchLogoButton;
    private readonly Panel linkRow;
    private readonly Panel splashImageRow;
    private readonly Panel splashSiteRow;
    private readonly Button pickSplashButton;
    private readonly Label splashImageLabel;

    private readonly SplashPreview splashPreview;
    private readonly PictureBox sidebarLogo;

    private enum AppKind { Link, Static, Php }
    private AppKind appKind = AppKind.Link;
    private readonly OptionCard typeLinkCard, typeStaticCard, typePhpCard;
    private readonly NavButton navType, navEngine;
    private readonly Panel pageType, pageEngine;
    private readonly CardPanel siteCard, projCard;
    private readonly TextBox folderBox, sqlBox, dbNameBox, dbUserBox, dbPassBox, phpDirBox, mariaDirBox;
    private readonly Panel dbPanel;
    private readonly OptionCard php83Card, php82Card, php81Card, php74Card;
    private string phpVersion = "8.2.36";
    private readonly Label sumEngine;
    private readonly NavButton navSite;
    private readonly NavButton navLogo;
    private readonly NavButton navSplash;
    private readonly NavButton navBuild;
    private readonly Panel pageSite;
    private readonly Panel pageLogo;
    private readonly Panel pageSplash;
    private readonly Panel pageBuild;

    private readonly Label sumSite;
    private readonly Label sumCredit;
    private readonly Label sumPhone;
    private readonly Label sumLogo;
    private readonly Label sumSplash;
    private readonly Label sumSecs;
    private readonly Button buildButton;
    private readonly Label statusLabel;

    private readonly CreditFooter sideCredit;
    private readonly BackdropPanel content;
    private readonly DropZone engZone;
    private readonly DropZone dbZone;
    private readonly Label autoLabel;
    private bool dropHot;
    private SiteScan lastScan;
    private string lastScanFolder = "";
    private readonly System.Collections.Generic.Dictionary<Control, Rectangle> baseBounds =
        new System.Collections.Generic.Dictionary<Control, Rectangle>();

    private SplashMode splashMode = SplashMode.Logo;
    private string splashImagePath;
    private byte[] splashImageBytes;
    private Bitmap splashThumb;

    private LogoMode mode = LogoMode.BuiltIn;
    private string logoPath;
    private Bitmap currentLogo;
    private Bitmap editedLogo;
    private byte[] rawIcoBytes;

    private const string DefaultCredit = Copy.DefaultCredit;
    private const string DefaultPhone = Copy.DefaultPhone;

    private Label MakeLabel(string text, float size, FontStyle style, Color color, Point loc)
    {
        Label l = new Label();
        l.Text = text;
        l.Font = Theme.F(size, style);
        l.ForeColor = color;
        l.AutoSize = true;
        l.RightToLeft = RightToLeft.Yes;
        l.BackColor = Color.Transparent;
        l.Location = loc;
        return l;
    }

    private TextBox MakeBox(Point loc, int width, string cue)
    {
        TextBox t = new TextBox();
        t.Location = loc;
        t.Width = width;
        t.RightToLeft = RightToLeft.No;
        t.Font = new Font("Consolas", 10f);
        t.BorderStyle = BorderStyle.FixedSingle;
        t.BackColor = Theme.Field;
        t.ForeColor = Theme.Text;
        t.Tag = cue;                 // real placeholder, attached as a label later
        return t;
    }

    private Button MakeButton(string text, Point loc, int width)
    {
        Button b = new Button();
        b.Text = text;
        b.Location = loc;
        b.Size = new Size(width, 34);
        b.RightToLeft = RightToLeft.Yes;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(36, 68, 105);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(16, 40, 66);
        b.BackColor = Color.FromArgb(13, 32, 56);
        b.Font = Theme.F(9f, FontStyle.Bold);
        b.ForeColor = Color.FromArgb(214, 231, 250);
        return b;
    }

    private const int PageWidth = 708;

    private static int TextWidth(string text, Font font)
    {
        try { return TextRenderer.MeasureText(text, font).Width; } catch { return 0; }
    }

    // Section header: title, step pill and subtitle, all aligned to the right edge.
    private void AddHeader(Panel page, string title, string sub, string step)
    {
        Label t = MakeLabel(title, 16f, FontStyle.Bold, Theme.Text, new Point(0, 0));
        int tw = TextWidth(title, t.Font);
        t.Location = new Point(Math.Max(0, PageWidth - tw), 0);
        page.Controls.Add(t);

        TagPill pill = new TagPill(step, 78);
        pill.Location = new Point(Math.Max(0, PageWidth - tw - 88), 5);
        page.Controls.Add(pill);

        Label sl = MakeLabel(sub, 9f, FontStyle.Regular, Theme.Muted, new Point(0, 34));
        int sw = TextWidth(sub, sl.Font);
        sl.Location = new Point(Math.Max(0, PageWidth - sw), 34);
        page.Controls.Add(sl);
    }

    // Right-aligns a small hint line at the bottom of a page.
    private void AddFoot(Panel page, string text, int y)
    {
        Label l = MakeLabel(text, 8.25f, FontStyle.Regular, Theme.Hint, new Point(0, y));
        int w = TextWidth(text, l.Font);
        l.Location = new Point(Math.Max(0, PageWidth - w), y);
        page.Controls.Add(l);
    }

    public BuilderForm()
    {
        Text = "شبّاك v" + ProgramVersion + " - حوّل موقعك لبرنامج";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(980, 640);
        MinimumSize = new Size(1016, 719);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        WindowState = FormWindowState.Maximized;
        BackColor = Theme.Bg;
        Font = Theme.F(9.75f, FontStyle.Regular);
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        LoadWindowIcon();

        // ---------- sidebar ----------
        Panel sidebar = new Panel();
        sidebar.Dock = DockStyle.Right;
        sidebar.Width = 212;
        sidebar.BackColor = Theme.Sidebar;

        sidebarLogo = new PictureBox();
        sidebarLogo.Size = new Size(40, 40);
        sidebarLogo.Location = new Point(158, 20);
        sidebarLogo.SizeMode = PictureBoxSizeMode.Zoom;
        try { sidebarLogo.Image = ImageLoader.DefaultLogo(64); } catch { }

        Label brandName = MakeLabel(Copy.AppName, 14f, FontStyle.Bold, Theme.Text, new Point(100, 22));
        Label brandVer = MakeLabel(Copy.VersionPrefix + ProgramVersion, 8.25f, FontStyle.Regular, Theme.Orange, new Point(100, 46));

        navType = new NavButton(Steps.Type, 1);
        navSite = new NavButton(Steps.Site, 2);
        navEngine = new NavButton(Steps.Engine, 3);
        navLogo = new NavButton(Steps.Logo, 4);
        navSplash = new NavButton(Steps.Splash, 5);
        navBuild = new NavButton(Steps.Build, 8);
        navSrv = new NavButton(Steps.Server, 7);
        navLic = new NavButton(Steps.License, 6);
        NavButton[] navs = { navType, navSite, navEngine, navLogo, navSplash, navLic, navSrv, navBuild };
        for (int i = 0; i < navs.Length; i++)
        {
            navs[i].SetBounds(10, 80 + i * 44, 192, 40);
            navs[i].Cursor = Cursors.Default; // passive progress indicator, steps change only with Back / Next
            sidebar.Controls.Add(navs[i]);
        }

        Label aboutLink = MakeLabel(Copy.About, 9f, FontStyle.Regular, Theme.Muted, new Point(0, 0));
        aboutLink.AutoSize = false; aboutLink.SetBounds(10, 80 + navs.Length * 44 + 10, 192, 26); aboutLink.TextAlign = ContentAlignment.MiddleCenter; aboutLink.Cursor = Cursors.Hand;
        aboutLink.Click += delegate { ShowAbout(); };
        brandVer.Cursor = Cursors.Hand; brandVer.Click += delegate { ShowAbout(); };
        sidebar.Controls.Add(aboutLink);

        CreditFooter sideFoot = new CreditFooter();
        sideFoot.Dock = DockStyle.Bottom;
        sideFoot.Height = 56;
        sideCredit = sideFoot;

        sidebar.Controls.Add(sidebarLogo);
        sidebar.Controls.Add(brandName);
        sidebar.Controls.Add(brandVer);
        sidebar.Controls.Add(sideFoot);
        sidebar.Paint += delegate(object s, PaintEventArgs e)
        {
            try { using (Pen p = new Pen(Color.FromArgb(20, 42, 68))) e.Graphics.DrawLine(p, 0, 0, 0, sidebar.Height); } catch { }
        };

        // ---------- content pages ----------
        BackdropPanel c = new BackdropPanel();
        content = c;
        content.Dock = DockStyle.Fill;

        pageType = new Panel(); pageType.Dock = DockStyle.Fill; pageType.BackColor = Color.Transparent; pageType.Padding = new Padding(30, 24, 30, 10);
        pageEngine = new Panel(); pageEngine.Dock = DockStyle.Fill; pageEngine.BackColor = Color.Transparent; pageEngine.Padding = new Padding(30, 24, 30, 10);
        pageSite = new Panel(); pageSite.Dock = DockStyle.Fill; pageSite.BackColor = Color.Transparent; pageSite.Padding = new Padding(30, 24, 30, 10);
        pageLogo = new Panel(); pageLogo.Dock = DockStyle.Fill; pageLogo.BackColor = Color.Transparent; pageLogo.Padding = new Padding(30, 24, 30, 10);
        pageSplash = new Panel(); pageSplash.Dock = DockStyle.Fill; pageSplash.BackColor = Color.Transparent; pageSplash.Padding = new Padding(30, 24, 30, 10);
        pageLic = new Panel(); pageLic.Dock = DockStyle.Fill; pageLic.BackColor = Color.Transparent; pageLic.Padding = new Padding(0); pageLic.AutoScroll = false;
        pageBuild = new Panel(); pageBuild.Dock = DockStyle.Fill; pageBuild.BackColor = Color.Transparent; pageBuild.Padding = new Padding(30, 24, 30, 10);

        // ----- page: type -----
        AddHeader(pageType, Copy.TypeTitle, Copy.TypeSub, Copy.StepPill(1));
        CardPanel typeCard = new CardPanel();
        typeCard.SetBounds(0, 66, 708, 250);
        typeCard.Controls.Add(MakeLabel("اختار نوع المشروع", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        typeLinkCard = new OptionCard("رابط موقع", "موقع شغال على الإنترنت، البرنامج يفتحه في نافذة.");
        typeStaticCard = new OptionCard("ملفات HTML / CSS / JS", "موقع جاهز في مجلد، بيتحط جوه الـ EXE.");
        typePhpCard = new OptionCard("موقع PHP + قاعدة بيانات", "جديد: ملفات PHP وقاعدة البيانات في EXE واحد بدون XAMPP.");
        typeLinkCard.SetBounds(14, 44, 216, 110); typeStaticCard.SetBounds(246, 44, 216, 110); typePhpCard.SetBounds(478, 44, 216, 110);
        typeLinkCard.Chosen += delegate { SetAppKind(AppKind.Link); };
        typeStaticCard.Chosen += delegate { SetAppKind(AppKind.Static); };
        typePhpCard.Chosen += delegate { SetAppKind(AppKind.Php); };
        typeCard.Controls.Add(typeLinkCard); typeCard.Controls.Add(typeStaticCard); typeCard.Controls.Add(typePhpCard);
        NoteBar typeNote = new NoteBar("بيشتغل على أي جهاز ويندوز من غير تثبيت حاجة. وضع PHP حجمه حوالي 45 ميجا.");
        typeNote.SetBounds(14, 176, 680, 44);
        typeCard.Controls.Add(typeNote);
        pageType.Controls.Add(typeCard);

        // ----- page: engine (PHP only) -----
        AddHeader(pageEngine, Copy.EngineTitle, Copy.EngineSub, Copy.StepPill(3));
        CardPanel engCard = new CardPanel();
        engCard.SetBounds(0, 66, 708, 330);
        engCard.Controls.Add(MakeLabel("نسخة PHP", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        php83Card = new OptionCard("PHP 8.3", "أحدث نسخة.");
        php82Card = new OptionCard("PHP 8.2", "موصى بها.");
        php81Card = new OptionCard("PHP 8.1", "لمواقع أقدم شوية.");
        php74Card = new OptionCard("PHP 7.4", "ويندوز 7 و 8 (قاعدة 10.4).");
        php83Card.SetBounds(14, 42, 164, 74); php82Card.SetBounds(190, 42, 164, 74); php81Card.SetBounds(366, 42, 164, 74); php74Card.SetBounds(542, 42, 152, 74);
        php74Card.Chosen += delegate { SetPhp("7.4.33"); };
        php83Card.Chosen += delegate { SetPhp("8.3.37"); };
        php82Card.Chosen += delegate { SetPhp("8.2.36"); };
        php81Card.Chosen += delegate { SetPhp("8.1.34"); };
        engCard.Controls.Add(php83Card); engCard.Controls.Add(php82Card); engCard.Controls.Add(php81Card); engCard.Controls.Add(php74Card);
        engCard.Controls.Add(MakeLabel("مجلد PHP جاهز (اختياري - فاضي = تحميل تلقائي من php.net)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 134)));
        phpDirBox = MakeBox(new Point(14, 158), 540, "فاضي = تحميل تلقائي (أو اسحب مجلد PHP هنا)");
        Button phpBtn = MakeButton("اختيار مجلد", new Point(566, 155), 120);
        phpBtn.Click += delegate { PickFolder(phpDirBox, "اختار مجلد PHP (فيه php.exe)"); };
        engCard.Controls.Add(phpDirBox); engCard.Controls.Add(phpBtn);
        engCard.Controls.Add(MakeLabel("مجلد MariaDB / MySQL جاهز (اختياري - فاضي = تحميل تلقائي)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 200)));
        mariaDirBox = MakeBox(new Point(14, 224), 540, "فاضي = تحميل تلقائي (أو اسحب مجلد MariaDB هنا)");
        Button mariaBtn = MakeButton("اختيار مجلد", new Point(566, 221), 120);
        mariaBtn.Click += delegate { PickFolder(mariaDirBox, "اختار مجلد MariaDB (فيه bin)"); };
        engCard.Controls.Add(mariaDirBox); engCard.Controls.Add(mariaBtn);
        engZone = new DropZone("اسحب مجلد PHP أو مجلد MariaDB هنا (أو اضغط اختيار مجلد)");
        engZone.SetBounds(14, 268, 680, 44);
        engCard.Controls.Add(engZone);
        pageEngine.Controls.Add(engCard);

        // ----- page: site -----
        AddHeader(pageSite, Copy.SiteTitle, Copy.SiteSub, Copy.StepPill(2));

        siteCard = new CardPanel();
        siteCard.SetBounds(0, 66, 708, 196);
        siteCard.Controls.Add(MakeLabel("بيانات الموقع", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        siteCard.Controls.Add(MakeLabel("رابط الموقع", 9.5f, FontStyle.Bold, Theme.Muted, new Point(14, 44)));
        urlBox = MakeBox(new Point(14, 68), 660, "مثال: google.com");
        siteCard.Controls.Add(urlBox);
        Label urlHint = MakeLabel("لو نسيت https:// البرنامج هيضيفها لوحده.", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 98));
        siteCard.Controls.Add(urlHint);

        NoteBar moveNote = new NoteBar("اسمك ورقم تليفونك مكانهم بقى في قسم «شاشة البداية».");
        moveNote.SetBounds(14, 130, 660, 44);
        siteCard.Controls.Add(moveNote);

        pageSite.Controls.Add(siteCard);

        projCard = new CardPanel();
        projCard.SetBounds(0, 66, 708, 330);
        projCard.Controls.Add(MakeLabel("ملفات المشروع", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        projCard.Controls.Add(MakeLabel("مجلد الموقع (فيه index.html أو index.php)", 9.5f, FontStyle.Bold, Theme.Muted, new Point(14, 42)));
        folderBox = MakeBox(new Point(14, 66), 540, "اسحب مجلد الموقع هنا، أو اضغط اختيار مجلد");
        Button folderBtn = MakeButton("اختيار مجلد", new Point(566, 63), 120);
        folderBtn.Click += delegate { PickFolder(folderBox, "اختار مجلد الموقع"); };
        projCard.Controls.Add(folderBox); projCard.Controls.Add(folderBtn);
        dbPanel = new Panel(); dbPanel.SetBounds(0, 116, 708, 200); dbPanel.BackColor = Color.Transparent;
        dbPanel.Controls.Add(MakeLabel("ملف قاعدة البيانات SQL (اختياري - بيتستورد أول تشغيل)", 9.5f, FontStyle.Bold, Theme.Muted, new Point(14, 8)));
        sqlBox = MakeBox(new Point(14, 32), 540, "ملف SQL لو موجود (مش إجباري)");
        Button sqlBtn = MakeButton("اختيار ملف", new Point(566, 29), 120);
        sqlBtn.Click += delegate { PickSql(); };
        dbPanel.Controls.Add(sqlBox); dbPanel.Controls.Add(sqlBtn);
        dbPanel.Controls.Add(MakeLabel("اسم القاعدة", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 74)));
        dbNameBox = MakeBox(new Point(14, 98), 200, "اسم القاعدة (بيتقرأ لوحده)");
        dbPanel.Controls.Add(MakeLabel("المستخدم", 9f, FontStyle.Bold, Theme.Muted, new Point(240, 74)));
        dbUserBox = MakeBox(new Point(240, 98), 200, "root");
        dbPanel.Controls.Add(MakeLabel("الباسورد (فاضي لو root)", 9f, FontStyle.Bold, Theme.Muted, new Point(466, 74)));
        dbPassBox = MakeBox(new Point(466, 98), 220, ""); 
        dbPanel.Controls.Add(dbNameBox); dbPanel.Controls.Add(dbUserBox); dbPanel.Controls.Add(dbPassBox);
        autoLabel = MakeLabel("", 8.25f, FontStyle.Regular, Theme.Green, new Point(14, 95));
        autoLabel.AutoSize = false;
        autoLabel.AutoEllipsis = true;
        autoLabel.Size = new Size(660, 16);
        projCard.Controls.Add(autoLabel);
        dbZone = new DropZone("اسحب ملف .sql هنا، وخلي اسم القاعدة واليوزر والباسورد زي config.php بتاع موقعك");
        dbZone.SetBounds(14, 144, 672, 44);
        dbPanel.Controls.Add(dbZone);
        projCard.Controls.Add(dbPanel);
        pageSite.Controls.Add(projCard);
        AddFoot(pageSite, "بيشتغل مع Edge أو Chrome أو Firefox، وبيفتح الموقع في نافذة لوحده.", 276);

        // ----- page: logo -----
        AddHeader(pageLogo, Copy.LogoTitle, Copy.LogoSub, Copy.StepPill(4));

        CardPanel logoCard = new CardPanel();
        logoCard.SetBounds(0, 66, 708, 216);
        logoCard.Controls.Add(MakeLabel("مصدر اللوجو", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));

        builtInCard = new OptionCard("لوجو جاهز", "لوجو شبّاك الأزرق، مظبوط على المربع كامل.");
        fileCard = new OptionCard("صورة من جهازي", "اختار صورة من الكمبيوتر، مع إمكانية القص والتكبير.");
        linkCard = new OptionCard("لينك صورة", "حط لينك صورة والبرنامج ينزّلها وقت الإنشاء.");
        builtInCard.SetBounds(14, 42, 216, 86);
        fileCard.SetBounds(246, 42, 216, 86);
        linkCard.SetBounds(478, 42, 216, 86);
        builtInCard.Chosen += delegate { SetMode(LogoMode.BuiltIn); };
        fileCard.Chosen += delegate { SetMode(LogoMode.File); };
        linkCard.Chosen += delegate { SetMode(LogoMode.Link); };
        logoCard.Controls.Add(builtInCard);
        logoCard.Controls.Add(fileCard);
        logoCard.Controls.Add(linkCard);

        fileChip = new Panel();
        fileChip.SetBounds(14, 142, 680, 56);
        fileChip.BackColor = Color.FromArgb(8, 22, 40);
        fileThumb = new PictureBox();
        fileThumb.SetBounds(10, 7, 42, 42);
        fileThumb.SizeMode = PictureBoxSizeMode.Zoom;
        fileThumb.BackColor = Color.FromArgb(12, 30, 52);
        fileNameLabel = MakeLabel("مفيش صورة مختارة", 9f, FontStyle.Bold, Theme.Text, new Point(64, 12));
        fileNameLabel.AutoEllipsis = true; fileNameLabel.AutoSize = false; fileNameLabel.Size = new Size(360, 20);
        fileDimsLabel = MakeLabel("", 8.25f, FontStyle.Regular, Theme.Hint, new Point(64, 32));
        changeLogoButton = MakeButton("تغيير الصورة", new Point(454, 11), 104);
        editLogoButton = MakeButton("تعديل (قص وتكبير)", new Point(566, 11), 104);
        changeLogoButton.Click += PickLogo;
        editLogoButton.Click += EditLogo;
        fileChip.Controls.Add(fileThumb);
        fileChip.Controls.Add(fileNameLabel);
        fileChip.Controls.Add(fileDimsLabel);
        fileChip.Controls.Add(changeLogoButton);
        fileChip.Controls.Add(editLogoButton);
        fileChip.Paint += delegate(object s, PaintEventArgs e)
        {
            try { using (Pen p = new Pen(Color.FromArgb(40, 76, 116))) { p.DashStyle = DashStyle.Dash; e.Graphics.DrawRectangle(p, 0, 0, fileChip.Width - 1, fileChip.Height - 1); } } catch { }
        };

        linkRow = new Panel();
        linkRow.SetBounds(14, 142, 680, 56);
        linkRow.BackColor = Color.Transparent;
        logoUrlBox = MakeBox(new Point(0, 12), 420, "https://example.com/logo.png");
        fetchLogoButton = MakeButton("تحميل الصورة", new Point(432, 8), 120);
        fetchLogoButton.Click += FetchLogo;
        linkRow.Controls.Add(logoUrlBox);
        linkRow.Controls.Add(fetchLogoButton);

        builtInHint = MakeLabel("هيستخدم لوجو شبّاك الجاهز - تقدر تختار صورة من جهازك أو من لينك في أي وقت.", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 154));
        logoCard.Controls.Add(builtInHint);
        logoCard.Controls.Add(fileChip);
        logoCard.Controls.Add(linkRow);
        pageLogo.Controls.Add(logoCard);

        CardPanel sizeCard = new CardPanel();
        sizeCard.SetBounds(0, 296, 708, 96);
        sizeCard.Controls.Add(MakeLabel("مقاس الصورة المفضل", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        sizeCard.Controls.Add(MakeLabel("مربعة PNG بخلفية شفافة، 512×512 بكسل أو أكبر (أقل حاجة 128×128).", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 38)));
        sizeCard.Controls.Add(MakeLabel("بيقبل: PNG / JPG / BMP / GIF / ICO - وأي صورة كبيرة بتتصغّر تلقائي.", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 60)));
        pageLogo.Controls.Add(sizeCard);

        // ----- page: splash -----
        AddHeader(pageSplash, Copy.SplashTitle, Copy.SplashSub, Copy.StepPill(5));

        splashPreview = new SplashPreview();
        splashPreview.SetBounds(0, 66, 190, 230);

        CardPanel splashCard = new CardPanel();
        splashCard.SetBounds(206, 66, 502, 330);
        splashCard.Controls.Add(MakeLabel("شكل شاشة البداية", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));

        splashLogoCard = new OptionCard("شعار + كريديت", "الشعار في النص مع اسمك ورقمك.");
        splashImageCard = new OptionCard("صورة من جهازي", "صورة بتملا الشاشة كلها.");
        splashSiteCard = new OptionCard("موقع يفتح الأول", "لينك تاني يفتح قبل الموقع الأساسي.");
        splashLogoCard.SetBounds(14, 42, 150, 92);
        splashImageCard.SetBounds(172, 42, 150, 92);
        splashSiteCard.SetBounds(330, 42, 150, 92);
        splashLogoCard.Chosen += delegate { SetSplashMode(SplashMode.Logo); };
        splashImageCard.Chosen += delegate { SetSplashMode(SplashMode.Image); };
        splashSiteCard.Chosen += delegate { SetSplashMode(SplashMode.Site); };
        splashCard.Controls.Add(splashLogoCard);
        splashCard.Controls.Add(splashImageCard);
        splashCard.Controls.Add(splashSiteCard);

        splashImageRow = new Panel();
        splashImageRow.SetBounds(14, 148, 470, 44);
        splashImageRow.BackColor = Color.Transparent;
        pickSplashButton = MakeButton("اختيار صورة الشاشة...", new Point(0, 4), 160);
        pickSplashButton.Click += PickSplashImage;
        splashImageLabel = MakeLabel("مفيش صورة مختارة", 8.25f, FontStyle.Regular, Theme.Hint, new Point(168, 13));
        splashImageLabel.AutoEllipsis = true; splashImageLabel.AutoSize = false; splashImageLabel.Size = new Size(300, 22);
        splashImageRow.Controls.Add(pickSplashButton);
        splashImageRow.Controls.Add(splashImageLabel);

        splashSiteRow = new Panel();
        splashSiteRow.SetBounds(14, 148, 470, 44);
        splashSiteRow.BackColor = Color.Transparent;
        introUrlBox = MakeBox(new Point(0, 9), 460, "مثال: https://your-intro-page.com");
        splashSiteRow.Controls.Add(introUrlBox);

        splashCard.Controls.Add(splashImageRow);
        splashCard.Controls.Add(splashSiteRow);

        splashCard.Controls.Add(MakeLabel("مدة ظهور الشاشة (بالثواني)", 9.5f, FontStyle.Bold, Theme.Muted, new Point(14, 214)));
        secondsBox = new SkinSpin();
        secondsBox.SetBounds(14, 238, 110, 30);
        secondsBox.Minimum = 0;
        secondsBox.Maximum = 30;
        secondsBox.Value = 3;
        secondsBox.Font = Theme.F(10f, FontStyle.Regular);
        secondsBox.BackColor = Theme.Field;
        secondsBox.ForeColor = Theme.Text;
        splashCard.Controls.Add(secondsBox);
        splashCard.Controls.Add(MakeLabel("من 0 (من غير شاشة بداية خالص) لحد 30 ثانية.", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 274)));

        pageSplash.Controls.Add(splashCard);
        pageSplash.Controls.Add(splashPreview);

        // ----- credit card (name + phone) -----
        CardPanel creditCard = new CardPanel();
        creditCard.SetBounds(206, 406, 502, 128);
        creditCard.Controls.Add(MakeLabel("اسمك ورقم تليفونك", 10f, FontStyle.Bold, Theme.Text, new Point(14, 10)));
        creditCard.Controls.Add(MakeLabel("بيظهروا تحت الشعار في شاشة البداية.", 8.25f, FontStyle.Regular, Theme.Hint, new Point(14, 34)));

        creditCard.Controls.Add(MakeLabel("الاسم", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 60)));
        creditBox = new TextBox();
        creditBox.Location = new Point(14, 82);
        creditBox.Width = 292;
        creditBox.RightToLeft = RightToLeft.Yes;
        creditBox.Font = Theme.F(10f, FontStyle.Regular);
        creditBox.BorderStyle = BorderStyle.FixedSingle;
        creditBox.BackColor = Theme.Field;
        creditBox.ForeColor = Theme.Text;
        creditBox.Text = DefaultCredit;
        creditCard.Controls.Add(creditBox);

        creditCard.Controls.Add(MakeLabel("رقم التليفون", 9f, FontStyle.Bold, Theme.Muted, new Point(322, 60)));
        phoneBox = new TextBox();
        phoneBox.Location = new Point(322, 82);
        phoneBox.Width = 166;
        phoneBox.RightToLeft = RightToLeft.No;
        phoneBox.Font = new Font("Consolas", 10f);
        phoneBox.BorderStyle = BorderStyle.FixedSingle;
        phoneBox.BackColor = Theme.Field;
        phoneBox.ForeColor = Theme.Text;
        phoneBox.Text = DefaultPhone;
        creditCard.Controls.Add(phoneBox);

        pageSplash.Controls.Add(creditCard);


        // ----- page: subscription + setup (step 7) -----
        licHost = new Panel(); licHost.BackColor = Color.Transparent; licHost.Width = 708; licHost.Height = 600;
        pageLic.Controls.Add(licHost);
        licScrollBar = new SkinScroll(); licScrollBar.Visible = false; pageLic.Controls.Add(licScrollBar); licScrollBar.BringToFront();
        licScrollBar.Scrolled += delegate { CenterLic(); };
        pageLic.Resize += delegate { UpdateLicScroll(); };
        Application.AddMessageFilter(new LicWheel(this));
        pageLic.Resize += delegate { CenterLic(); };
        AddHeader(licHost, Copy.LicenseTitle, Copy.LicenseSub, Copy.StepPill(6));
        licCard = new CardPanel();
        licCard.Controls.Add(MakeLabel("وضع الاشتراك (للمشاريع المحلية HTML / PHP فقط)", 10f, FontStyle.Bold, Theme.Text, new Point(14, 10)));
        licEnable = LicCheck("فعّل حماية النسخة", false); licEnable.CheckedChanged += delegate { LayoutLic(); };
        // Two modes: a subscription bound to machines, or a trial counted from the first open.
        licModeSub = new SkinRadio(); licModeSub.Text = "اشتراك"; licModeSub.Checked = true;
        licModeTrial = new SkinRadio(); licModeTrial.Text = "نسخة تجريبية";
        foreach (RadioButton rb in new[] { licModeSub, licModeTrial }) { rb.ForeColor = Theme.Text; rb.RightToLeft = RightToLeft.Yes; rb.CheckedChanged += delegate { LayoutLic(); }; licCard.Controls.Add(rb); }
        trialDaysLabel = MakeLabel("مدة التجربة (أيام)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialDaysLabel);
        trialDaysBox = new SkinSpin(); trialDaysBox.Minimum = 1; trialDaysBox.Maximum = 3650; trialDaysBox.Value = 14; trialDaysBox.BackColor = Theme.Field; trialDaysBox.ForeColor = Theme.Text; licCard.Controls.Add(trialDaysBox);
        trialDevLabel = MakeLabel("اسم المطوّر", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialDevLabel);
        trialDevBox = TrialBox(Copy.DefaultDevName, 0);
        trialPhoneLabel = MakeLabel("رقم المطوّر", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialPhoneLabel);
        trialPhoneBox = TrialBox(Copy.DefaultPhone, 0);
        trialPhoneBox.RightToLeft = RightToLeft.No;
        trialPhoneBox.Font = new Font("Consolas", 10f);
        // كل شاشة بيشوفها العميل: عنوانها ونصها من هنا.
        trialWelcomeTitleLabel = MakeLabel("عنوان شاشة الترحيب", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWelcomeTitleLabel);
        trialWelcomeTitleBox = TrialBox(Copy.TrialWelcomeTitle, 44);
        trialWelcomeLabel = MakeLabel("نص شاشة الترحيب", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWelcomeLabel);
        trialWelcomeBox = TrialBox(Copy.TrialWelcome, 66);
        trialWelcomeSecsLabel = MakeLabel("مدة ظهورها (ثواني)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWelcomeSecsLabel);
        trialWelcomeSecs = new SkinSpin(); trialWelcomeSecs.Minimum = 1; trialWelcomeSecs.Maximum = 120; trialWelcomeSecs.Value = Copy.TrialWelcomeSeconds; trialWelcomeSecs.BackColor = Theme.Field; trialWelcomeSecs.ForeColor = Theme.Text; licCard.Controls.Add(trialWelcomeSecs);
        trialVideoLabel = MakeLabel("لينك فيديو الشرح (يظهر QR في شاشة الترحيب — سيبها فاضية من غير QR)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialVideoLabel);
        trialVideoBox = TrialBox("", 0);
        trialVideoBox.RightToLeft = RightToLeft.No;
        trialWelcomeModeLabel = MakeLabel("شاشة الترحيب", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWelcomeModeLabel);
        trialWelcomeOnce = new SkinRadio(); trialWelcomeOnce.Text = "تظهر أول مرة فقط"; trialWelcomeOnce.Checked = true;
        trialWelcomeAlways = new SkinRadio(); trialWelcomeAlways.Text = "تظهر كل مرة";
        foreach (RadioButton rb in new[] { trialWelcomeOnce, trialWelcomeAlways }) { rb.ForeColor = Theme.Text; rb.RightToLeft = RightToLeft.Yes; rb.CheckedChanged += delegate { LayoutLic(); }; licCard.Controls.Add(rb); }
        trialEndTitleLabel = MakeLabel("عنوان رسالة انتهاء التجربة", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialEndTitleLabel);
        trialEndTitleBox = TrialBox(Copy.TrialEndTitle, 44);
        trialMsgLabel = MakeLabel("نص رسالة انتهاء التجربة", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialMsgLabel);
        trialMsgBox = TrialBox(Copy.TrialMessage, 66);
        trialWaLabel = MakeLabel("رقم واتساب المطوّر (بصيغة دولية: 201508090753)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWaLabel);
        trialWaBox = TrialBox(Copy.WaNumber, 0);
        trialWaBox.RightToLeft = RightToLeft.No;
        trialWaBox.Font = new Font("Consolas", 10f);
        trialWaMsgLabel = MakeLabel("رسالة واتساب الجاهزة", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(trialWaMsgLabel);
        trialWaMsgBox = TrialBox(Copy.WaText, 44);
        bkFolderLabel = MakeLabel("مجلد النسخ الاحتياطي الافتراضي (سيبه فاضي = البرنامج يسأل العميل أول فتح)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(bkFolderLabel);
        bkFolderBox = new TextBox(); bkFolderBox.RightToLeft = RightToLeft.No; bkFolderBox.BackColor = Theme.Field; bkFolderBox.ForeColor = Theme.Text; bkFolderBox.BorderStyle = BorderStyle.FixedSingle; bkFolderBox.Text = ""; licCard.Controls.Add(bkFolderBox);
        bkBrowseBtn = LicMiniButton("تصفح");
        bkBrowseBtn.Click += delegate
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "اختار مجلد النسخ الاحتياطي الافتراضي";
                if (bkFolderBox.Text.Trim().Length > 0 && System.IO.Directory.Exists(bkFolderBox.Text.Trim())) d.SelectedPath = bkFolderBox.Text.Trim();
                if (d.ShowDialog() == DialogResult.OK) bkFolderBox.Text = d.SelectedPath;
            }
        };
        licCard.Controls.Add(bkBrowseBtn);
        bkTimeLabel = MakeLabel("ساعة النسخة اليومية (HH:mm)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(bkTimeLabel);
        bkKeepLabel = MakeLabel("عدد النسخ المحفوظة (1 = نسخة واحدة بتتبدل كل يوم)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(bkKeepLabel);
        bkKeepBox = new SkinSpin(); bkKeepBox.Minimum = 1; bkKeepBox.Maximum = 50; bkKeepBox.Value = 5; bkKeepBox.BackColor = Theme.Field; bkKeepBox.ForeColor = Theme.Text; licCard.Controls.Add(bkKeepBox);
        bkTimeBox = new TextBox(); bkTimeBox.RightToLeft = RightToLeft.No; bkTimeBox.BackColor = Theme.Field; bkTimeBox.ForeColor = Theme.Text; bkTimeBox.BorderStyle = BorderStyle.FixedSingle; bkTimeBox.Font = new Font("Consolas", 10f); bkTimeBox.Text = ""; licCard.Controls.Add(bkTimeBox);
        devMsgLabel = MakeLabel("نص رسالة «الجهاز مش مطابق»", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(devMsgLabel);
        devMsgBox = TrialBox(Copy.DeviceMismatch, 66);
        deniedPreviewBtn = LicMiniButton("معاينة رسالة الجهاز");
        deniedPreviewBtn.Click += delegate { Shubbak.Design.TrialScreen.Denied(TrialCopyFromPage()); };
        licCard.Controls.Add(deniedPreviewBtn);
        trialNote = MakeLabel("النسخة التجريبية مش مربوطة ببصمة جهاز: العد يبدأ أول مرة العميل يفتح النسخة، والتاريخ بيتحفظ في أكتر من مكان.", 8.5f, FontStyle.Regular, Theme.Hint, new Point(14, 0)); licCard.Controls.Add(trialNote);
        trialPreviewBtn = LicMiniButton("معاينة رسالة الانتهاء");
        trialPreviewBtn.Click += delegate { PreviewTrialScreen(); };
        licCard.Controls.Add(trialPreviewBtn);
        trialWelcomePreviewBtn = LicMiniButton("معاينة شاشة الترحيب");
        trialWelcomePreviewBtn.Click += delegate { PreviewTrialWelcome(); };
        licCard.Controls.Add(trialWelcomePreviewBtn);
        licRDays = new SkinRadio(); licRDays.Text = "عدد أيام من أول تشغيل"; licRDays.Checked = true;
        licRDate = new SkinRadio(); licRDate.Text = "تاريخ انتهاء";
        licRNone = new SkinRadio(); licRNone.Text = "من غير مدة";
        foreach (RadioButton rb in new[] { licRDays, licRDate, licRNone }) { rb.ForeColor = Theme.Text; rb.RightToLeft = RightToLeft.Yes; rb.CheckedChanged += delegate { LayoutLic(); }; licCard.Controls.Add(rb); }
        licDaysBox = new SkinSpin(); licDaysBox.Minimum = 0; licDaysBox.Maximum = 3650; licDaysBox.Value = 30; licDaysBox.BackColor = Theme.Field; licDaysBox.ForeColor = Theme.Text; licCard.Controls.Add(licDaysBox);
        licDatePick = new DateTimePicker(); licDatePick.Format = DateTimePickerFormat.Short; licDatePick.Value = DateTime.Today.AddDays(30); licCard.Controls.Add(licDatePick);
        // Hardware ID: the customer's machine fingerprint, read with Shubbak-HWID.exe.
        licHwidLabel = MakeLabel("أجهزة العميل المسجّلة (Hardware ID) — 0 من 10", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(licHwidLabel);
        // One subscription can cover several machines. Step 6 shows the registered numbers in
        // one field; the numbers themselves are added on their own page (the button below).
        licHwidBox = new TextBox(); licHwidBox.ReadOnly = true; licHwidBox.RightToLeft = RightToLeft.No; licHwidBox.BackColor = Theme.Field; licHwidBox.ForeColor = Theme.Text; licHwidBox.BorderStyle = BorderStyle.FixedSingle; licHwidBox.Font = Theme.F(10f, FontStyle.Bold); licCard.Controls.Add(licHwidBox);
        licAddBtn = LicMiniButton("إضافة جهاز");
        licAddBtn.Click += delegate { ShowDevPage(true); };
        licCard.Controls.Add(licAddBtn);
        licHwidRead = LicMiniButton("بصمة الجهاز ده");
        licHwidRead.Click += delegate
        {
            string id = HwidWin.Id();
            if (id.Length == 0) { MessageBox.Show("مقدرتش أقرا سيريال الهارد أو الماذربورد على الجهاز ده.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); return; }
            AddDevice(id, true);
        };
        licCard.Controls.Add(licHwidRead);
        // Hands the customer-facing tool to the vendor: it is embedded in this EXE, so no
        // download is needed. Saved on the desktop, and the message shows the path.
        licSaveTool = LicMiniButton("حفظ أداة البصمة");
        licSaveTool.Click += delegate { SaveHwidTool(); };
        licCard.Controls.Add(licSaveTool);
        licBindCheck = LicCheck("ربط تلقائي بأول جهاز يفتح النسخة (لو القايمة فاضية)", false); licCard.Controls.Add(licBindCheck);
        licNoteOffline = MakeLabel("أوفلاين بالكامل: البرنامج بيتحقق من التاريخ ومن بصمة الجهاز، ومفيش أي اتصال بسيرفر.", 8.5f, FontStyle.Regular, Theme.Hint, new Point(14, 0)); licCard.Controls.Add(licNoteOffline);
        licAfterLabel = MakeLabel("بعد انتهاء الاشتراك يفتح", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); licCard.Controls.Add(licAfterLabel);
        licAfterKind = new SkinCombo(); licAfterKind.Items.AddRange(new object[] { "رابط موقع", "صفحة HTML (ملف)", "رسالة جاهزة" }); licAfterKind.SelectedIndex = 0; licAfterKind.RightToLeft = RightToLeft.Yes; licAfterKind.SelectedIndexChanged += delegate { LayoutLic(); }; licCard.Controls.Add(licAfterKind);
        licAfterUrl = new TextBox(); licAfterUrl.RightToLeft = RightToLeft.No; licAfterUrl.BackColor = Theme.Field; licAfterUrl.ForeColor = Theme.Text; licAfterUrl.BorderStyle = BorderStyle.FixedSingle; licAfterUrl.Text = ""; licCard.Controls.Add(licAfterUrl);
        licAfterMsg = new TextBox(); licAfterMsg.Multiline = true; licAfterMsg.RightToLeft = RightToLeft.Yes; licAfterMsg.BackColor = Theme.Field; licAfterMsg.ForeColor = Theme.Text; licAfterMsg.BorderStyle = BorderStyle.FixedSingle; licAfterMsg.Text = "انتهى الاشتراك. تواصل مع المطوّر للتجديد."; licCard.Controls.Add(licAfterMsg);
        licAfterHtml = new TextBox(); licAfterHtml.ReadOnly = true; licAfterHtml.RightToLeft = RightToLeft.Yes; licAfterHtml.BackColor = Theme.Field; licAfterHtml.ForeColor = Theme.Text; licAfterHtml.BorderStyle = BorderStyle.FixedSingle; licAfterHtml.Text = "اسحب ملف HTML هنا أو دوس للاختيار"; licAfterHtml.AllowDrop = true; licAfterHtml.Cursor = Cursors.Hand;
        licAfterHtml.DragEnter += delegate (object so, DragEventArgs de) { de.Effect = de.Data != null && de.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
        licAfterHtml.DragDrop += delegate (object so, DragEventArgs de) { try { string[] f = de.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0) licAfterHtml.Text = f[0]; } catch { } };
        licAfterHtml.Click += delegate { using (OpenFileDialog ofd = new OpenFileDialog()) { ofd.Filter = "HTML|*.html;*.htm"; if (ofd.ShowDialog() == DialogResult.OK) licAfterHtml.Text = ofd.FileName; } };
        licCard.Controls.Add(licAfterHtml);
        licCard.Controls.Add(licEnable);
        licHost.Controls.Add(licCard);

        // ----- step 6, second page: add a device -----
        devHost = new Panel(); devHost.BackColor = Color.Transparent; devHost.Width = 708; devHost.Height = 420; devHost.Visible = false;
        pageLic.Controls.Add(devHost);
        AddHeader(devHost, "إضافة جهاز للاشتراك", "اكتب رقم جهاز العميل أو خُد بصمة الجهاز اللي شغّال، وكرر لكل جهاز.", Copy.StepPill(6));
        devCard = new CardPanel();
        devTitle = MakeLabel("الجهاز رقم 1 من 10", 10f, FontStyle.Bold, Theme.Text, new Point(14, 10)); devCard.Controls.Add(devTitle);
        devBox = new TextBox(); devBox.RightToLeft = RightToLeft.No; devBox.BackColor = Theme.Field; devBox.ForeColor = Theme.Text; devBox.BorderStyle = BorderStyle.FixedSingle; devBox.CharacterCasing = CharacterCasing.Upper; devBox.Font = Theme.F(10f, FontStyle.Bold); devBox.TextChanged += delegate { devBox.ForeColor = devBox.Text.Trim().Length == 0 || Fingerprint.Valid(devBox.Text) ? Theme.Text : Theme.Red; }; devCard.Controls.Add(devBox);
        devReadBtn = LicMiniButton("بصمة الجهاز ده");
        devReadBtn.Click += delegate
        {
            string id = HwidWin.Id();
            if (id.Length == 0) { MessageBox.Show("مقدرتش أقرا سيريال الهارد أو الماذربورد على الجهاز ده.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); return; }
            AddDevice(id, true);
        };
        devCard.Controls.Add(devReadBtn);
        devAddBtn = LicMiniButton("إضافة الجهاز");
        devAddBtn.Click += delegate { AddDevice(devBox.Text, true); };
        devCard.Controls.Add(devAddBtn);
        devBackBtn = LicMiniButton("رجوع للاشتراك");
        devBackBtn.Click += delegate { ShowDevPage(false); };
        devCard.Controls.Add(devBackBtn);
        licDevList = new ListBox(); licDevList.BorderStyle = BorderStyle.FixedSingle; licDevList.BackColor = Theme.Field; licDevList.ForeColor = Theme.Text; licDevList.RightToLeft = RightToLeft.No; licDevList.Font = Theme.F(10f, FontStyle.Bold); licDevList.IntegralHeight = false; devCard.Controls.Add(licDevList);
        licDelBtn = LicMiniButton("حذف المحدد");
        licDelBtn.Click += delegate
        {
            int i = licDevList.SelectedIndex;
            if (i < 0) { MessageBox.Show("اختار رقم من القايمة الأول.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); return; }
            licDevList.Items.RemoveAt(i); UpdateDeviceLabel();
        };
        devCard.Controls.Add(licDelBtn);
        devHint = MakeLabel("الأرقام المسجّلة دلوقتي — تشيل أي واحد بالزر تحتها.", 8.5f, FontStyle.Regular, Theme.Hint, new Point(14, 0)); devCard.Controls.Add(devHint);
        devHost.Controls.Add(devCard);
        LayoutDev();

        setCard = new CardPanel();
        setCard.Controls.Add(MakeLabel("شكل الملف النهائي", 10f, FontStyle.Bold, Theme.Text, new Point(14, 10)));
        licOutKind = new SkinCombo(); licOutKind.Items.AddRange(new object[] { "EXE واحد", "ملف Setup (للعملاء)", "الاتنين" }); licOutKind.SelectedIndex = 0; licOutKind.RightToLeft = RightToLeft.Yes; licOutKind.SelectedIndexChanged += delegate { LayoutLic(); }; setCard.Controls.Add(licOutKind);
        licNameLabel = MakeLabel("اسم البرنامج في التثبيت", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 0)); setCard.Controls.Add(licNameLabel);
        licSetupName = new TextBox(); licSetupName.RightToLeft = RightToLeft.Yes; licSetupName.BackColor = Theme.Field; licSetupName.ForeColor = Theme.Text; licSetupName.BorderStyle = BorderStyle.FixedSingle; setCard.Controls.Add(licSetupName);
        licDesk = new SkinCheck(); licDesk.Text = "اختصار على سطح المكتب"; licDesk.Checked = true;
        licMenu = new SkinCheck(); licMenu.Text = "اختصار في قائمة ابدأ"; licMenu.Checked = true;
        licUninst = new SkinCheck(); licUninst.Text = "برنامج إزالة (Uninstall) - بيسأل عن البيانات"; licUninst.Checked = true;
        foreach (CheckBox cb in new[] { licDesk, licMenu, licUninst }) { cb.ForeColor = Theme.Text; cb.RightToLeft = RightToLeft.Yes; setCard.Controls.Add(cb); }
        licHost.Controls.Add(setCard);
        LayoutLic();

        // ----- page: build -----
        buildHost = new Panel(); buildHost.BackColor = Color.Transparent; buildHost.Width = 708; buildHost.Height = 700;
        pageBuild.Controls.Add(buildHost);
        buildScroll = new SkinScroll(); buildScroll.Visible = false; pageBuild.Controls.Add(buildScroll); buildScroll.BringToFront();
        buildScroll.Scrolled += delegate { CenterBuild(); };
        pageBuild.Resize += delegate { UpdateBuildScroll(); };
        Application.AddMessageFilter(new BuildWheel(this));
        AddHeader(buildHost, Copy.BuildTitle, Copy.BuildSub, Copy.StepPill(8));

        CardPanel sumCard = new CardPanel();
        sumCard.SetBounds(0, 66, 708, 396);
        sumCard.Controls.Add(MakeLabel("ملخص الإعدادات", 10f, FontStyle.Bold, Theme.Text, new Point(14, 12)));
        sumSite = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 44));
        sumCredit = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 78));
        sumPhone = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 112));
        sumLogo = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 146));
        sumSplash = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 180));
        sumSecs = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 214));
        sumEngine = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 248));
        sumCard.Controls.Add(sumEngine);
        sumCard.Controls.Add(sumSite);
        sumCard.Controls.Add(sumCredit);
        sumCard.Controls.Add(sumPhone);
        sumCard.Controls.Add(sumLogo);
        sumCard.Controls.Add(sumSplash);
        sumCard.Controls.Add(sumSecs);
        sumCard.Controls.Add(MakeLabel("رقم الإصدار (بيظهر في خصائص الملف > تفاصيل)", 9f, FontStyle.Bold, Theme.Muted, new Point(14, 316)));
        sumServer = MakeLabel("", 9f, FontStyle.Regular, Theme.Text, new Point(14, 282)); sumCard.Controls.Add(sumServer);
        versionBox = new TextBox();
        versionBox.Location = new Point(544, 340);
        versionBox.Width = 150;
        versionBox.RightToLeft = RightToLeft.No;
        versionBox.Font = new Font("Consolas", 10f);
        versionBox.BorderStyle = BorderStyle.FixedSingle;
        versionBox.BackColor = Theme.Field;
        versionBox.ForeColor = Theme.Text;
        versionBox.Text = "1.0.0";
        versionBox.AllowDrop = true;
        versionBox.DragEnter += delegate (object so, DragEventArgs de) { de.Effect = de.Data != null && de.Data.GetDataPresent(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None; };
        versionBox.DragDrop += delegate (object so, DragEventArgs de) { try { string t = ((string)de.Data.GetData(DataFormats.Text) ?? "").Trim(); if (t.Length > 0 && t.Length < 24) versionBox.Text = t; } catch { } };
        versionHint = MakeLabel("مثال: 1.0.0 أو 2.3.1 (من 1 لـ 4 أرقام بينهم نقط)", 8.25f, FontStyle.Regular, Theme.Hint, new Point(180, 344));
        sumCard.Controls.Add(versionBox);
        sumCard.Controls.Add(versionHint);
        versionBox.TextChanged += delegate
        {
            bool ok = BuildCore.IsValidVersion(versionBox.Text);
            versionBox.ForeColor = ok ? Theme.Text : Color.FromArgb(255, 106, 90);
            versionHint.Text = ok ? "مثال: 1.0.0 أو 2.3.1 (من 1 لـ 4 أرقام بينهم نقط)" : "رقم الإصدار غلط: أرقام بينها نقط بس (كل رقم لحد 65535).";
            if (ok) BuildCore.AppVersion = versionBox.Text.Trim();
        };
        embedBrowser = new SkinCheck(); embedBrowser.Text = "ضمّن متصفح جوه البرنامج (لويندوز 7 وأجهزة من غير متصفح) - بيزوّد حوالي 85 ميجا";
        embedBrowser.ForeColor = Theme.Text; embedBrowser.RightToLeft = RightToLeft.Yes; embedBrowser.SetBounds(200, 370, 500, 22); embedBrowser.Checked = false;
        sumCard.Controls.Add(embedBrowser);
        sumCard.Height = 396;
        buildHost.Controls.Add(sumCard);


        CardPanel buildCard = new CardPanel();
        buildCard.SetBounds(0, 474, 708, 176);
        buildCard.Paint += delegate(object s, PaintEventArgs e)
        {
            try
            {
                // soft blue glow behind the button
                for (int i = 3; i >= 1; i--)
                {
                    Rectangle g = new Rectangle(10 - i * 3, 10 - i * 2, 688 + i * 6, 60 + i * 4);
                    using (Pen p = new Pen(Color.FromArgb(9 * i, Theme.Blue), 3))
                    using (GraphicsPath path = ImageLoader.RoundedRect(g, 14))
                        e.Graphics.DrawPath(p, path);
                }
            }
            catch { }
        };
        buildButton = new Button();
        buildButton.Text = Copy.StartBuild;
        buildButton.SetBounds(172, 16, 270, 48);
        buildButton.Font = Theme.F(12f, FontStyle.Bold);
        buildButton.FlatStyle = FlatStyle.Flat;
        buildButton.FlatAppearance.BorderSize = 0;
        buildButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 178, 255);
        buildButton.BackColor = Theme.Blue;
        buildButton.ForeColor = Theme.OnBlue;
        buildButton.Cursor = Cursors.Hand;
        buildButton.Click += BuildExe;
        Button clearIconsButton = new Button();
        clearIconsButton.Text = "امسح كاش الأيقونات";
        clearIconsButton.SetBounds(16, 16, 148, 48);
        clearIconsButton.Font = Theme.F(9f, FontStyle.Bold);
        clearIconsButton.FlatStyle = FlatStyle.Flat;
        clearIconsButton.FlatAppearance.BorderSize = 1;
        clearIconsButton.FlatAppearance.BorderColor = Theme.Orange;
        clearIconsButton.BackColor = Color.FromArgb(9, 26, 47);
        clearIconsButton.ForeColor = Theme.Orange;
        clearIconsButton.Cursor = Cursors.Hand;
        clearIconsButton.Click += delegate
        {
            if (MessageBox.Show("ده هيقفل Explorer ويفتحه تاني (شريط المهام هيختفي ثواني) ويمسح كاش الأيقونات. أكمّل؟", "شبّاك",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Status(IconRefresh.ClearCache(), true);
        };
        buildCard.Controls.Add(clearIconsButton);
        Button androidButton = new Button();
        androidButton.Text = "تصدير APK / AAB";
        androidButton.SetBounds(450, 16, 226, 48);
        androidButton.Font = Theme.F(11f, FontStyle.Bold);
        androidButton.FlatStyle = FlatStyle.Flat; androidButton.FlatAppearance.BorderSize = 1; androidButton.FlatAppearance.BorderColor = Theme.Green;
        androidButton.BackColor = Color.FromArgb(9, 26, 47); androidButton.ForeColor = Theme.Green; androidButton.Cursor = Cursors.Hand;
        androidButton.Click += delegate { OpenAndroid(); };
        buildCard.Controls.Add(androidButton);
        progBar = new ProgBar(); progBar.SetBounds(16, 76, 660, 22); buildCard.Controls.Add(progBar);
        statusLabel = MakeLabel("كل حاجة جاهزة - البرنامج هيتعمل كملف EXE واحد في المكان اللي هتختاره.", 9f, FontStyle.Regular, Theme.Green, new Point(16, 106));
        statusLabel.AutoSize = false;
        statusLabel.Size = new Size(660, 60);
        statusLabel.TextAlign = ContentAlignment.MiddleCenter;
        buildCard.Controls.Add(buildButton);
        buildCard.Controls.Add(statusLabel);
        buildHost.Controls.Add(buildCard);

        pageSrv = new Panel(); pageSrv.Dock = DockStyle.Fill; pageSrv.BackColor = Color.Transparent; pageSrv.Visible = false;
        srvHost = new Panel(); srvHost.BackColor = Color.Transparent; srvHost.Size = new Size(708, 300);
        pageSrv.Controls.Add(srvHost);
        pageSrv.Resize += delegate { srvHost.Location = new Point(Math.Max(0, (pageSrv.ClientSize.Width - 708) / 2), 24); };
        AddHeader(srvHost, Copy.ServerTitle, Copy.ServerSub, Copy.StepPill(7));
        content.Controls.Add(pageSrv);
        CardPanel serverCard = new CardPanel();
        serverCard.SetBounds(0, 66, 708, 168);
        lanCheck = new SkinCheck(); lanCheck.Text = "تشغيل وضع السيرفر (الشبكة المحلية)";
        lanCheck.ForeColor = Theme.Text; lanCheck.RightToLeft = RightToLeft.Yes; lanCheck.SetBounds(14, 40, 680, 22); lanCheck.Checked = false;
        serverCard.Controls.Add(lanCheck);
        Label lanDesc = MakeLabel("باقي الأجهزة على نفس الراوتر تشوف التطبيق من المتصفح بس، كلها على نفس البيانات. وقت فتح البرنامج بيسأل: سيرفر أو لوحده. لو البورت مشغول بيختار بورت فاضي لوحده، والعنوان وكود QR بيظهروا في نافذة البداية.", 8.25f, FontStyle.Regular, Theme.Muted, new Point(14, 66));
        lanDesc.AutoSize = false; lanDesc.SetBounds(14, 66, 680, 36); lanDesc.TextAlign = ContentAlignment.TopRight;
        serverCard.Controls.Add(lanDesc);
        Label lanPassLbl = MakeLabel("كلمة سر للأجهزة التانية (اختياري)", 8.5f, FontStyle.Regular, Theme.Muted, new Point(14, 118));
        lanPassLbl.AutoSize = false; lanPassLbl.SetBounds(420, 118, 274, 20); lanPassLbl.TextAlign = ContentAlignment.MiddleRight;
        serverCard.Controls.Add(lanPassLbl);
        lanPassBox = new TextBox(); lanPassBox.SetBounds(270, 116, 140, 24); lanPassBox.RightToLeft = RightToLeft.No; lanPassBox.BorderStyle = BorderStyle.FixedSingle;
        lanPassBox.BackColor = Theme.Field; lanPassBox.ForeColor = Theme.Text; lanPassBox.Font = new Font("Segoe UI", 10f); lanPassBox.UseSystemPasswordChar = true; lanPassBox.Enabled = false;
        serverCard.Controls.Add(lanPassBox);
        Label lanPortLbl = MakeLabel("البورت (تلقائي لو مشغول)", 8.5f, FontStyle.Regular, Theme.Muted, new Point(14, 118));
        lanPortLbl.Text = "البورت"; lanPortLbl.AutoSize = false; lanPortLbl.SetBounds(212, 118, 50, 20); lanPortLbl.TextAlign = ContentAlignment.MiddleRight;
        serverCard.Controls.Add(lanPortLbl);
        lanPortBox = new NumericUpDown(); lanPortBox.SetBounds(14, 116, 66, 24); lanPortBox.Minimum = 1024; lanPortBox.Maximum = 65535; lanPortBox.Value = 8080;
        lanPortBox.BackColor = Theme.Field; lanPortBox.ForeColor = Theme.Text; lanPortBox.Enabled = false;
        serverCard.Controls.Add(lanPortBox);
        lanAutoCheck = new SkinCheck(); lanAutoCheck.Text = "اختيار تلقائي"; lanAutoCheck.ForeColor = Theme.Text; lanAutoCheck.RightToLeft = RightToLeft.Yes;
        lanAutoCheck.SetBounds(84, 116, 124, 24); lanAutoCheck.Checked = true; lanAutoCheck.Enabled = false;
        serverCard.Controls.Add(lanAutoCheck);
        lanCheck.CheckedChanged += delegate { lanPassBox.Enabled = lanCheck.Checked; lanPortBox.Enabled = lanCheck.Checked; lanAutoCheck.Enabled = lanCheck.Checked; RefreshSummary(); RefreshNav(); };
        srvHost.Controls.Add(serverCard);
        AddFoot(buildHost, "بيشتغل على ويندوز 7/10/11 من غير برامج إضافية، وبيفتح الموقع في نافذة لوحده.", 664);

        content.Controls.Add(pageType);
        content.Controls.Add(pageEngine);
        content.Controls.Add(pageBuild);
        content.Controls.Add(pageLic);
        content.Controls.Add(pageSplash);
        content.Controls.Add(pageLogo);
        content.Controls.Add(pageSite);

        Controls.Add(content);
        Controls.Add(sidebar);

        wizBar = new Panel(); wizBar.Dock = DockStyle.Bottom; wizBar.Height = 64; wizBar.BackColor = Theme.Sidebar; wizBar.RightToLeft = RightToLeft.Yes;
        wizNext = new Button(); wizNext.Text = Copy.Next; wizBack = new Button(); wizBack.Text = Copy.Back;
        foreach (Button wb in new Button[] { wizNext, wizBack }) { wb.Size = new Size(150, 42); wb.FlatStyle = FlatStyle.Flat; wb.Font = Theme.F(11f, FontStyle.Bold); wb.Cursor = Cursors.Hand; wb.FlatAppearance.BorderSize = 1; wb.FlatAppearance.BorderColor = Theme.CardBorder; wb.BackColor = Theme.Card; wb.ForeColor = Theme.Text; wb.RightToLeft = RightToLeft.Yes; wizBar.Controls.Add(wb); }
        wizNext.BackColor = Theme.Blue; wizNext.ForeColor = Theme.OnBlue; wizNext.FlatAppearance.BorderSize = 0;
        wizHint = new Label(); wizHint.AutoSize = false; wizHint.Size = new Size(420, 42); wizHint.TextAlign = ContentAlignment.MiddleCenter; wizHint.ForeColor = Theme.Red; wizHint.Font = Theme.F(9f, FontStyle.Regular); wizHint.BackColor = Color.Transparent; wizHint.RightToLeft = RightToLeft.Yes; wizBar.Controls.Add(wizHint);
        wizBar.Resize += delegate { LayoutWizBar(); };
        wizNext.Click += delegate { WizGo(1); }; wizBack.Click += delegate { WizGo(-1); };
        Controls.Add(wizBar);

        // Placeholders are separate grey labels, never the field text, so a sample
        // path can never end up in a build.
        WirePlaceholders(this); try { SkinKit.Apply(this); } catch { }

        // Two independent drop paths (OLE + WM_DROPFILES) on every control.
        EnableDrop(this);
        InstallNativeDrop(this);

        // Maximised window, fixed-width content kept centred.
        foreach (Panel p in AllPages()) CaptureBase(p);
        Resize += delegate { LayoutPages(); };
        LayoutPages();

        AcceptButton = buildButton;
        phoneBox.TextChanged += delegate { RefreshPreview(); RefreshSummary(); RefreshFooter(); RefreshNav(); };
        creditBox.TextChanged += delegate { RefreshPreview(); RefreshSummary(); RefreshFooter(); RefreshNav(); };
        urlBox.TextChanged += delegate { RefreshNav(); };
        secondsBox.ValueChanged += delegate { RefreshPreview(); };
        SetMode(LogoMode.BuiltIn);
        SetSplashMode(SplashMode.Logo);
        SetPhp("8.2.36");
        if (Program.Demo)
        {
            urlBox.Text = "mystore.com";
            folderBox.Text = "C:\\xampp\\htdocs\\mystore";
            sqlBox.Text = "C:\\backup\\mystore.sql";
        }
        SetAppKind((AppKind)Program.StartKind);
        RefreshFooter();
        ShowSection(Program.StartSection);
    }

    private void LoadWindowIcon()
    {
        try
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream("shubbak.ico"))
            {
                if (s == null) return;
                Icon tmp = new Icon(s);
                Icon = (Icon)tmp.Clone();
                tmp.Dispose();
            }
        }
        catch { }
    }


    // Wizard order: type, site, engine (PHP only), logo, splash, subscription, build.
    private int[] StepOrder() { return appKind == AppKind.Php ? new int[] { 0, 1, 2, 3, 4, 6, 7, 5 } : new int[] { 0, 1, 3, 4, 6, 7, 5 }; }

    private void LayoutWizBar()
    {
        try
        {
            int w = wizBar.ClientSize.Width - 212; // sidebar is on the right
            int cx = Math.Max(0, w / 2);
            wizNext.Location = new Point(Math.Max(10, cx - 400), 11);
            wizBack.Location = new Point(Math.Max(10, cx + 250), 11);
            wizHint.Location = new Point(Math.Max(10, cx - 210), 11);
        }
        catch { }
    }

    private void WizGo(int dir)
    {
        try
        {
            int[] ord = StepOrder();
            int pos = Array.IndexOf(ord, curStep);
            if (pos < 0) pos = 0;
            wizHint.Text = "";
            if (dir > 0)
            {
                if (curStep == 1)
                {
                    if (appKind == AppKind.Link && urlBox.Text.Trim().Length == 0) { wizHint.Text = "اكتب رابط الموقع الأول."; return; }
                    if (appKind != AppKind.Link && (folderBox.Text.Trim().Length == 0 || !Directory.Exists(folderBox.Text.Trim()))) { wizHint.Text = "اختار مجلد الموقع الأول."; return; }
                }
                if (curStep == 3 && currentLogo == null) { wizHint.Text = "اختار صورة اللوجو الأول."; return; }
                if (curStep == 4 && creditBox.Text.Trim().Length == 0) { wizHint.Text = "اكتب الاسم اللي يظهر في شاشة البداية."; return; }
            }
            int np = Math.Max(0, Math.Min(ord.Length - 1, pos + dir));
            ShowSection(ord[np]);
        }
        catch { }
    }

    private void UpdateWizBar()
    {
        try
        {
            int[] ord = StepOrder();
            int pos = Array.IndexOf(ord, curStep);
            wizBack.Visible = pos > 0;
            wizNext.Visible = pos >= 0 && pos < ord.Length - 1;
            wizNext.Text = pos == ord.Length - 2 ? Copy.NextToBuild : Copy.Next;
            LayoutWizBar();
        }
        catch { }
    }

    private void ShowSection(int idx)
    {
        try
        {
            if (idx == 2 && appKind != AppKind.Php) idx = 1;
            curStep = idx;
            pageType.Visible = idx == 0;
            pageSite.Visible = idx == 1;
            pageEngine.Visible = idx == 2;
            pageLogo.Visible = idx == 3;
            pageSplash.Visible = idx == 4;
            pageBuild.Visible = idx == 5;
            pageLic.Visible = idx == 6;
            pageSrv.Visible = idx == 7; navSrv.ActiveItem = idx == 7;
            navLic.ActiveItem = idx == 6;
            navType.ActiveItem = idx == 0;
            navSite.ActiveItem = idx == 1;
            navEngine.ActiveItem = idx == 2;
            navLogo.ActiveItem = idx == 3;
            navSplash.ActiveItem = idx == 4;
            navBuild.ActiveItem = idx == 5;
            RefreshNav(); UpdateWizBar();
            if (idx == 5) { RefreshSummary(); UpdateBuildScroll(); }
        }
        catch { }
    }

    private void RefreshNav()
    {
        try
        {
            navType.Done = true;
            navSite.Done = appKind == AppKind.Link ? urlBox.Text.Trim().Length > 0 : folderBox.Text.Trim().Length > 0;
            navEngine.Done = appKind == AppKind.Php;
            navEngine.Enabled = appKind == AppKind.Php;
            navLogo.Done = currentLogo != null;
            navSplash.Done = creditBox.Text.Trim().Length > 0;
            navBuild.Done = false;
            navSrv.Done = curStep == 5 || lanCheck != null && lanCheck.Checked;
            navLic.Done = curStep == 5 || curStep == 7 || licEnable != null && licEnable.Checked;
        }
        catch { }
    }

    private void SetAppKind(AppKind k)
    {
        try
        {
            appKind = k;
            typeLinkCard.Selected = k == AppKind.Link;
            typeStaticCard.Selected = k == AppKind.Static;
            typePhpCard.Selected = k == AppKind.Php;
            siteCard.Visible = k == AppKind.Link;
            projCard.Visible = k != AppKind.Link;
            dbPanel.Visible = k == AppKind.Php;
            RefreshNav();
            RefreshSummary();
        }
        catch { }
    }

    private void SetPhp(string v)
    {
        phpVersion = v;
        php83Card.Selected = v.StartsWith("8.3");
        php82Card.Selected = v.StartsWith("8.2");
        php81Card.Selected = v.StartsWith("8.1");
        php74Card.Selected = v.StartsWith("7.4");
        Runtimes.Win7 = v.StartsWith("7.");
        try { if (embedBrowser != null && v.StartsWith("7.")) embedBrowser.Checked = true; } catch { }
    }

    // ---- drag and drop: drop folders/files on the window or on a field ----
    private static readonly string[] ImgExt = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico", ".tif", ".tiff" };

    private void EnableDrop(Control c)
    {
        try
        {
            c.AllowDrop = true;
            c.DragEnter += OnDragEnterPath;
            c.DragOver += OnDragEnterPath;
            c.DragLeave += OnDragLeavePath;
            c.DragDrop += OnDropPath;
            foreach (Control ch in c.Controls) EnableDrop(ch);
        }
        catch { }
    }

    private void OnDragEnterPath(object sender, DragEventArgs e)
    {
        try
        {
            bool ok = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
            if (ok) SetDropHot(true);
        }
        catch { }
    }

    private void OnDragLeavePath(object sender, EventArgs e)
    {
        SetDropHot(false);
    }

    // The page paints a big dashed frame and the drop zones light up, so a drag
    // over the window never looks like nothing is happening.
    private void SetDropHot(bool hot)
    {
        try
        {
            if (dropHot == hot) return;
            dropHot = hot;
            content.DropHint = hot;
            content.DropHintText = pageEngine.Visible
                ? "أفلت مجلد PHP أو MariaDB هنا"
                : (pageSite.Visible ? "أفلت مجلد الموقع أو ملف .sql هنا" : "أفلت الملف أو المجلد هنا");
            content.Invalidate();
            if (engZone != null) engZone.Hot = hot;
            if (dbZone != null) dbZone.Hot = hot;
        }
        catch { }
    }

    // The WM_DROPFILES fallback: a window message filter plus a per-control hook,
    // which is what gets a drop through when the program runs elevated (UIPI).
    private readonly System.Collections.Generic.List<DropSink> dropSinks =
        new System.Collections.Generic.List<DropSink>();

    private void InstallNativeDrop(Control root)
    {
        try
        {
            DropSink sink = new DropSink(root, RouteDrop);
            dropSinks.Add(sink);      // keep it alive, otherwise the GC unhooks it
            sink.Attach();
            System.Collections.Generic.List<Control> kids = new System.Collections.Generic.List<Control>();
            foreach (Control c in root.Controls) kids.Add(c);
            foreach (Control c in kids)
            {
                if (c is TextBox || c is Panel) InstallNativeDrop(c);
            }
        }
        catch { }
    }

    private void WirePlaceholders(Control root)
    {
        try
        {
            System.Collections.Generic.List<Control> kids = new System.Collections.Generic.List<Control>();
            foreach (Control c in root.Controls) kids.Add(c);
            foreach (Control c in kids)
            {
                TextBox tb = c as TextBox;
                if (tb != null && tb.Tag is string) Placeholder.Attach(tb, (string)tb.Tag);
                else WirePlaceholders(c);
            }
        }
        catch { }
    }

    private static bool HasFile(string dir, string rel) { try { return File.Exists(Path.Combine(dir, rel)); } catch { return false; } }

    private void OnDropPath(object sender, DragEventArgs e)
    {
        try
        {
            string[] paths = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)
                ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            RouteDrop(sender as Control, paths);
        }
        catch (Exception ex) { Status("مقدرتش أقرا اللي اتسحب: " + ex.Message, false); }
        finally { SetDropHot(false); }
    }

    // Every drop ends up here, whichever way Windows delivered it.
    private void RouteDrop(Control target, string[] paths)
    {
        try
        {
            if (paths == null || paths.Length == 0) return;
            SetDropHot(false);
            string p = paths[0];
            DropKit.Log("drop on " + (target == null ? "(window)" : target.GetType().Name) + " -> " + p);
            bool isDir = Directory.Exists(p);
            string ext = isDir ? "" : Path.GetExtension(p).ToLowerInvariant();
            bool isImg = Array.IndexOf(ImgExt, ext) >= 0;

            // 1) the exact field the pointer was over
            if (target == phpDirBox)
            {
                string php = Runtimes.FindPhpDir(p);
                if (php != null) { phpDirBox.Text = php; Status("تم: مجلد PHP.", true); }
                else Status("المجلد ده مفيهوش php.exe (ومفيش جواه مجلد php).", false);
                RefreshNav(); return;
            }
            if (target == mariaDirBox)
            {
                string maria = Runtimes.FindMariaDir(p);
                if (maria != null) { mariaDirBox.Text = maria; Status("تم: مجلد MariaDB.", true); }
                else Status("المجلد ده مفيهوش bin\\mysqld.exe (ومفيش جواه مجلد mysql).", false);
                RefreshNav(); return;
            }
            if (target == folderBox)
            {
                if (isDir) { folderBox.Text = p; Status("تم: مجلد الموقع.", true); AutoDetectFolder(); }
                else Status("اسحب مجلد الموقع نفسه، مش ملف.", false);
                return;
            }
            if (target == sqlBox)
            {
                if (ext == ".sql") { sqlBox.Text = p; Status("تم: ملف SQL " + System.IO.Path.GetFileName(p) + " (" + SiteScan.FmtSize(new FileInfo(p).Length) + ").", true); }
                else Status("ده مش ملف .sql.", false);
                return;
            }

            if (pageLic.Visible)
            {
                if (!isDir && (ext == ".html" || ext == ".htm"))
                {
                    licEnable.Checked = true; licAfterKind.SelectedIndex = 1; licAfterHtml.Text = p; LayoutLic();
                    Status("تم: صفحة HTML بتاعة انتهاء الاشتراك.", true);
                }
                else Status("الصفحة دي بتقبل ملف HTML واحد (لصفحة انتهاء الاشتراك).", false);
                RefreshNav(); return;
            }
            if (pageLogo.Visible)
            {
                if (isImg) LoadLogoFile(p); else Status("الصفحة دي بتقبل صورة بس.", false);
            }
            else if (pageSplash.Visible)
            {
                if (isImg && splashMode == SplashMode.Image) { pendingSplashPath = p; PickSplashImage(null, EventArgs.Empty); }
                else Status("اختار \"صورة\" كشاشة بداية الأول وبعدين اسحب الصورة.", false);
            }
            else if (pageEngine.Visible)
            {
                if (!isDir) { Status("اسحب مجلد PHP أو مجلد MariaDB (مش ملف).", false); return; }
                if (HasFile(p, "php.exe")) { phpDirBox.Text = p; Status("تم: مجلد PHP.", true); }
                else if (HasFile(p, "bin\\mysqld.exe") || HasFile(p, "bin\\mariadbd.exe")) { mariaDirBox.Text = p; Status("تم: مجلد MariaDB.", true); }
                else if (HasFile(p, "php\\php.exe")) { phpDirBox.Text = Path.Combine(p, "php"); Status("تم: مجلد PHP.", true); }
                else if (HasFile(p, "mysql\\bin\\mysqld.exe") || HasFile(p, "mysql\\bin\\mariadbd.exe")) { mariaDirBox.Text = Path.Combine(p, "mysql"); Status("تم: مجلد MariaDB.", true); }
                else Status("المجلد ده مفيهوش php.exe ولا bin\\mysqld.exe.", false);
            }
            else if (pageSite.Visible && appKind != AppKind.Link)
            {
                if (isDir) { folderBox.Text = p; Status("تم: مجلد الموقع.", true); AutoDetectFolder(); }
                else if (ext == ".sql" && appKind == AppKind.Php) { sqlBox.Text = p; Status("تم: ملف SQL " + System.IO.Path.GetFileName(p) + " (" + SiteScan.FmtSize(new FileInfo(p).Length) + ").", true); }
                else Status("اسحب مجلد الموقع، أو ملف .sql.", false);
            }
            RefreshNav();
        }
        catch (Exception ex) { Status("مقدرتش أقرا اللي اتسحب: " + ex.Message, false); }
    }

    private void PickFolder(TextBox target, string title)
    {
        try
        {
            string start = target.Text.Trim();
            if (start.Length > 0 && !Directory.Exists(start)) start = null;
            string picked = FolderPicker.Pick(this, title, start);
            if (picked == null) return;
            target.Text = picked;
            RefreshNav();
            if (target == folderBox) AutoDetectFolder();
        }
        catch (Exception ex) { Status("مقدرتش أفتح الاختيار: " + ex.Message, false); }
    }

    // Works out, by itself, what kind of project the folder holds, which config file
    // has the database settings, and whether there is an SQL dump to import.
    private void AutoDetectFolder()
    {
        try
        {
            string folder = folderBox.Text.Trim();
            if (folder.Length == 0 || !Directory.Exists(folder)) return;
            SiteScan scan = SiteScanner.Scan(folder);
            lastScan = scan;
            lastScanFolder = folder;
            DropKit.Log("auto-detect " + folder + " -> php=" + scan.IsPhp + " db=" + scan.DbName +
                " user=" + scan.DbUser + " sql=" + scan.SqlRel + " config=" + scan.ConfigRel);

            if (scan.IsPhp && appKind != AppKind.Php) SetAppKind(AppKind.Php);
            else if (!scan.IsPhp && appKind == AppKind.Link) SetAppKind(AppKind.Static);

            if (appKind == AppKind.Php && scan.HasDb)
            {
                if (scan.DbName.Length > 0) dbNameBox.Text = scan.DbName;
                if (scan.DbUser.Length > 0) dbUserBox.Text = scan.DbUser;
                dbPassBox.Text = scan.DbPass ?? "";
            }
            if (appKind == AppKind.Php && scan.SqlRel.Length > 0 && sqlBox.Text.Trim().Length == 0)
                sqlBox.Text = Path.Combine(folder, scan.SqlRel.Replace('/', Path.DirectorySeparatorChar));

            autoLabel.Text = "اكتشاف تلقائي: " + scan.Summary();
            autoLabel.ForeColor = scan.HasDb || scan.IsPhp ? Theme.Green : Theme.Muted;
            Status("اكتشاف تلقائي: " + scan.Summary(), true);
            RefreshNav();
            RefreshSummary();
        }
        catch (Exception ex) { DropKit.Log("auto-detect failed: " + ex.Message); }
    }

    private Panel[] AllPages()
    {
        return new Panel[] { pageType, pageSite, pageEngine, pageLogo, pageSplash };
    }

    private void CaptureBase(Panel page)
    {
        try
        {
            foreach (Control c in page.Controls)
                if (!baseBounds.ContainsKey(c)) baseBounds.Add(c, c.Bounds);
        }
        catch { }
    }

    // Keeps the 708px design width centred in a maximised window instead of pinned
    // to one edge with a big empty area beside it.
    private void LayoutPages()
    {
        try
        {
            foreach (Panel page in AllPages())
            {
                if (page == null) continue;
                int w = page.ClientSize.Width, h = page.ClientSize.Height;
                // One fixed vertical offset for every page, so the layout does not jump
                // when you change section in a maximised window.
                int dx = (w - (PageWidth + 60)) / 2;
                int dy = Math.Max(0, (h - 660) / 2);
                foreach (Control c in page.Controls)
                {
                    Rectangle b;
                    if (!baseBounds.TryGetValue(c, out b)) continue;
                    c.Bounds = new Rectangle(b.X + dx, b.Y + dy, b.Width, b.Height);
                }
            }
        }
        catch { }
    }

    private void PickSql()
    {
        try
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "ملف SQL|*.sql|كل الملفات|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) { sqlBox.Text = d.FileName; Status("تم: ملف SQL.", true); }
            }
        }
        catch (Exception ex) { Status("مقدرتش أفتح الاختيار: " + ex.Message, false); }
    }

    private void RefreshFooter()
    {
        try
        {
            string credit = creditBox.Text.Trim();
            string phone = phoneBox.Text.Trim();
            sideCredit.Set(credit.Length > 0 ? credit : DefaultCredit, phone);
        }
        catch { }
    }

    private void RefreshPreview()
    {
        try
        {
            Image shown = editedLogo ?? currentLogo;
            string m = splashMode == SplashMode.Image ? "imag" : (splashMode == SplashMode.Site ? "site" : "logo");
            splashPreview.SetState(shown, splashThumb, m, phoneBox.Text.Trim(), creditBox.Text.Trim());
        }
        catch { }
    }

    private void RefreshSummary()
    {
        try
        {
            string url = appKind == AppKind.Link ? urlBox.Text.Trim() : folderBox.Text.Trim();
            string what = appKind == AppKind.Link ? "الموقع" : "المجلد";
            sumSite.Text = what + ":  " + (url.Length > 0 ? url : "(لسه مكتبتوش)");
            sumSite.ForeColor = url.Length > 0 ? Theme.Text : Theme.Red;
            if (appKind == AppKind.Php)
                sumEngine.Text = "المحرك:  PHP " + phpVersion + " + MariaDB" + (sqlBox.Text.Trim().Length > 0 ? " + ملف SQL" : "") + "  (قاعدة: " + dbNameBox.Text.Trim() + ")";
            else if (appKind == AppKind.Static) sumEngine.Text = "المحرك:  سيرفر محلي صغير (HTML / CSS / JS)";
            else sumEngine.Text = "المحرك:  مفيش (رابط مباشر)";
            string cr = creditBox.Text.Trim();
            sumCredit.Text = "الاسم في شاشة البداية:  " + (cr.Length > 0 ? cr : "(فاضي)");
            sumCredit.ForeColor = cr.Length > 0 ? Theme.Text : Theme.Red;
            string ph = phoneBox.Text.Trim();
            sumPhone.Text = "رقم التليفون:  " + (ph.Length > 0 ? ph : "(فاضي - مش هيظهر)");
            string logoText;
            if (mode == LogoMode.BuiltIn) logoText = "لوجو شبّاك الجاهز";
            else if (currentLogo == null) logoText = "(لسه مختارتوش)";
            else logoText = (logoPath != null ? Path.GetFileName(logoPath) : "صورة من لينك") + (editedLogo != null ? " - اتعدلت" : "");
            sumLogo.Text = "اللوجو:  " + logoText;
            sumLogo.ForeColor = (mode != LogoMode.BuiltIn && currentLogo == null) ? Theme.Red : Theme.Text;
            string splashText = splashMode == SplashMode.Image ? "صورة من جهازي" + (splashImageBytes != null ? "" : " (لسه مختارتوش)") :
                (splashMode == SplashMode.Site ? "موقع يفتح الأول" : "شعار + كريديت");
            sumSplash.Text = "شاشة البداية:  " + splashText;
            if (sumServer != null && lanCheck != null) sumServer.Text = "وضع السيرفر:  " + (lanCheck.Checked ? "شغال - بورت " + (int)lanPortBox.Value + (lanAutoCheck.Checked ? " (تلقائي)" : " (ثابت)") + (lanPassBox.Text.Length > 0 ? " - بكلمة سر" : "") : "مقفول");
            sumSecs.Text = "مدة الظهور:  " + ((int)secondsBox.Value) + " ثواني";
        }
        catch { }
    }

    private void SetMode(LogoMode newMode)
    {
        try
        {
            mode = newMode;
            builtInCard.Selected = newMode == LogoMode.BuiltIn;
            fileCard.Selected = newMode == LogoMode.File;
            linkCard.Selected = newMode == LogoMode.Link;
            fileChip.Visible = newMode == LogoMode.File;
            linkRow.Visible = newMode == LogoMode.Link;
            builtInHint.Visible = newMode == LogoMode.BuiltIn;

            if (newMode == LogoMode.BuiltIn)
            {
                ClearLogoState();
                Bitmap builtIn = ImageLoader.DefaultLogo(512);
                currentLogo = builtIn;
                editLogoButton.Enabled = false;
                fileNameLabel.Text = "هيستخدم لوجو شبّاك الجاهز";
                fileDimsLabel.Text = "";
            }
            else
            {
                editLogoButton.Enabled = currentLogo != null;
                if (currentLogo == null)
                {
                    fileNameLabel.Text = "مفيش صورة مختارة";
                    fileDimsLabel.Text = newMode == LogoMode.File ? "اختار صورة اللوجو من جهازك" : "";
                }
            }
            RefreshPreview();
            RefreshNav();
        }
        catch { }
    }

    private void ClearLogoState()
    {
        if (editedLogo != null) { try { editedLogo.Dispose(); } catch { } editedLogo = null; }
        if (currentLogo != null) { try { currentLogo.Dispose(); } catch { } currentLogo = null; }
        rawIcoBytes = null;
        logoPath = null;
        try { fileThumb.Image = null; } catch { }
    }

    private void ShowThumb(Image img)
    {
        try
        {
            Image old = fileThumb.Image;
            fileThumb.Image = null;
            if (old != null) { try { old.Dispose(); } catch { } }
            if (img != null) fileThumb.Image = new Bitmap(img);
        }
        catch { fileThumb.Image = null; }
    }

    private void PickLogo(object sender, EventArgs e)
    {
        try
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "اختار صورة اللوجو";
                ofd.Filter = "الصور|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff|كل الملفات|*.*";
                if (ofd.ShowDialog() != DialogResult.OK) return;
                LoadLogoFile(ofd.FileName);
            }
        }
        catch (Exception ex) { Status("حصلت مشكلة في اختيار الصورة: " + ex.Message, false); }
    }

    private void LoadLogoFile(string path)
    {
        try
        {
            Bitmap loaded = ImageLoader.FromFile(path);
            ClearLogoState();
            currentLogo = loaded;
            logoPath = path;
            rawIcoBytes = ImageLoader.IsIco(path) ? File.ReadAllBytes(path) : null;
            ShowThumb(loaded);
            editLogoButton.Enabled = true;
            fileNameLabel.ForeColor = Theme.Text;
            fileNameLabel.Text = Path.GetFileName(path);
            fileDimsLabel.Text = loaded.Width + "×" + loaded.Height + " بكسل";
            RefreshPreview();
            Status("تم تحميل الصورة. اضغط \"تعديل\" عشان تقصها وتظبطها.", true);
            EditLogo(null, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ClearLogoState();
            editLogoButton.Enabled = false;
            fileNameLabel.Text = "الصورة دي مش راضية تتقري";
            fileDimsLabel.Text = "";
            Status("مقدرتش أقرا الصورة: " + ex.Message + " - جرب صورة PNG أو JPG تانية.", false);
        }
    }

    private void FetchLogo(object sender, EventArgs e)
    {
        string url = logoUrlBox.Text.Trim();
        if (url.Length == 0) { Status("اكتب لينك الصورة الأول.", false); return; }
        if (url.Length > 2000) { Status("اللينك طويل أوي.", false); return; }

        Cursor previous = Cursor;
        Cursor = Cursors.WaitCursor;
        fetchLogoButton.Enabled = false;
        try
        {
            string finalUrl;
            Bitmap loaded = ImageLoader.FromUrl(url, out finalUrl);
            ClearLogoState();
            currentLogo = loaded;
            logoPath = null;
            rawIcoBytes = null;
            editLogoButton.Enabled = true;
            fileNameLabel.ForeColor = Theme.Text;
            fileNameLabel.Text = "صورة من لينك";
            fileDimsLabel.Text = loaded.Width + "×" + loaded.Height + " بكسل";
            fileChip.Visible = true;
            ShowThumb(loaded);
            RefreshPreview();
            Status("تم تنزيل الصورة. تقدر تعدلها أو تبني البرنامج على طول.", true);
        }
        catch (Exception ex)
        {
            ClearLogoState();
            editLogoButton.Enabled = false;
            Status("مقدرتش أنزّل الصورة: " + ex.Message, false);
        }
        finally
        {
            fetchLogoButton.Enabled = true;
            Cursor = previous;
        }
    }

    private void EditLogo(object sender, EventArgs e)
    {
        if (currentLogo == null) return;
        try
        {
            using (LogoEditorForm editor = new LogoEditorForm(currentLogo))
            {
                if (editor.ShowDialog(this) != DialogResult.OK || !editor.Accepted) return;
                Bitmap square = editor.RenderSquare(512);
                if (editedLogo != null) { try { editedLogo.Dispose(); } catch { } }
                editedLogo = square;
                ShowThumb(editedLogo);
                fileNameLabel.Text = (logoPath != null ? Path.GetFileName(logoPath) : "لوجو اللينك") + " (اتعدل)";
                RefreshPreview();
            }
        }
        catch (Exception ex)
        {
            Status("حصلت مشكلة في محرر اللوجو: " + ex.Message, false);
        }
    }

    private void SetSplashMode(SplashMode newMode)
    {
        try
        {
            splashMode = newMode;
            splashLogoCard.Selected = newMode == SplashMode.Logo;
            splashImageCard.Selected = newMode == SplashMode.Image;
            splashSiteCard.Selected = newMode == SplashMode.Site;
            splashImageRow.Visible = newMode == SplashMode.Image;
            splashSiteRow.Visible = newMode == SplashMode.Site;
            RefreshPreview();
        }
        catch { }
    }

    private string pendingSplashPath;

    private void PickSplashImage(object sender, EventArgs e)
    {
        try
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "اختار صورة شاشة البداية";
                ofd.Filter = "الصور|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|كل الملفات|*.*";
                string chosenPath;
                if (pendingSplashPath != null) { chosenPath = pendingSplashPath; pendingSplashPath = null; }
                else { if (ofd.ShowDialog() != DialogResult.OK) return; chosenPath = ofd.FileName; }
                using (Bitmap loaded = ImageLoader.FromFile(chosenPath))
                {
                    int maxW = 1600;
                    Bitmap toStore = loaded;
                    Bitmap resized = null;
                    if (loaded.Width > maxW)
                    {
                        int h = Math.Max(1, (int)Math.Round((double)loaded.Height * maxW / loaded.Width));
                        resized = new Bitmap(maxW, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(resized))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(loaded, new Rectangle(0, 0, maxW, h));
                        }
                        toStore = resized;
                    }
                    try
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            toStore.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                            splashImageBytes = ms.ToArray();
                        }
                        splashImagePath = ofd.FileName;
                        if (splashThumb != null) { try { splashThumb.Dispose(); } catch { } }
                        splashThumb = new Bitmap(toStore);
                        splashImageLabel.ForeColor = Theme.Text;
                        splashImageLabel.Text = Path.GetFileName(ofd.FileName) + "  (" + toStore.Width + "×" + toStore.Height + ")";
                        RefreshPreview();
                        Status("صورة شاشة البداية اتظبطت.", true);
                    }
                    finally
                    {
                        if (resized != null) resized.Dispose();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            splashImageBytes = null;
            splashImagePath = null;
            splashImageLabel.ForeColor = Theme.Hint;
            splashImageLabel.Text = "الصورة دي مش راضية تتقري";
            Status("مقدرتش أقرا صورة الشاشة: " + ex.Message, false);
        }
    }

    // A subscription build with no registered machine would open everywhere, so the build
    // is refused here instead of shipping it. The runtime refuses it as well.
    private bool LicenceSettingsOk()
    {
        if (licEnable == null || !licEnable.Checked) return true;
        if (licModeTrial != null && licModeTrial.Checked) return true;
        if (DeviceIds().Count > 0) return true;
        Status("مفيش أي جهاز مسجّل في الترخيص. ضيف رقم جهاز واحد على الأقل (أو اختار «نسخة تجريبية») قبل البناء.", false);
        ShowSection(6);
        return false;
    }

    private void OpenAndroid()
    {
        if (!LicenceSettingsOk()) return;
        try
        {
            AndroidJob j = new AndroidJob();
            j.Kind = appKind == AppKind.Link ? "link" : (appKind == AppKind.Static ? "static" : "php");
            if (appKind == AppKind.Link)
            {
                string u = urlBox.Text.Trim(); if (u.Length == 0) { Status("اكتب رابط الموقع الأول.", false); ShowSection(0); return; }
                if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) u = "https://" + u; j.Url = u;
            }
            else
            {
                string f = folderBox.Text.Trim(); if (f.Length == 0 || !Directory.Exists(f)) { Status("اختار مجلد الموقع الأول.", false); ShowSection(0); return; }
                j.Folder = f;
                if (appKind == AppKind.Php) { string sq = sqlBox.Text.Trim(); if (sq.Length > 0 && File.Exists(sq)) j.SqlPath = sq; string dn = dbNameBox.Text.Trim(); if (dn.Length > 0) j.DbName = dn; }
            }
            AttachAndroidLicence(j);
            Image src = editedLogo ?? (Image)currentLogo;
            if (src != null) { string ip = Path.Combine(Path.GetTempPath(), "shubbak-icon-" + Guid.NewGuid().ToString("N") + ".png"); src.Save(ip, System.Drawing.Imaging.ImageFormat.Png); j.IconPath = ip; }
            string dname = creditBox.Text.Trim(); if (dname.Length == 0) dname = "My App";
            string ver = versionBox.Text.Trim(); string[] vp = ver.Split('.'); ver = vp.Length >= 3 ? vp[0] + "." + vp[1] + "." + vp[2] : ver;
            using (AndroidForm af = new AndroidForm(j, appKind == AppKind.Php, dname, ver)) af.ShowDialog(this);
        }
        catch (Exception ex) { Status("مشكلة في تصدير الأندرويد: " + ex.Message, false); }
    }

    // The phone gets the same words and the same rules the vendor set on step 6. With the
    // licence switch off nothing is written, and the app opens exactly as before.
    private void AttachAndroidLicence(AndroidJob j)
    {
        if (licEnable == null || !licEnable.Checked) return;
        Shubbak.Design.TrialCopy tc = TrialCopyFromPage();
        AndroidLicense.Block b = new AndroidLicense.Block();
        b.Mode = licModeTrial.Checked ? "trial" : "sub";
        b.Days = (int)trialDaysBox.Value;
        foreach (string id in (licHwidBox.Text ?? "").Split(new[] { ',', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string t = id.Trim();
            if (t.Length > 0) b.Hwids.Add(t);
        }
        b.DevName = tc.DevName;
        b.DevPhone = tc.DevPhone;
        b.Wa = tc.WhatsApp;
        b.WaMsg = tc.WhatsAppText;
        b.DeniedText = tc.DeniedText;
        b.WelcomeTitle = tc.WelcomeTitle;
        b.WelcomeText = tc.WelcomeText;
        b.WelcomeSecs = tc.WelcomeSeconds;
        b.WelcomeMode = trialWelcomeAlways != null && trialWelcomeAlways.Checked ? "always" : "once";
        b.VideoUrl = tc.VideoUrl;
        b.EndTitle = tc.EndTitle;
        b.EndText = tc.EndText;
        j.LicenseJson = Encoding.UTF8.GetString(AndroidLicense.Json(b));
        j.QrPng = AndroidLicense.QrPng(b.VideoUrl);
    }

    private void BuildExe(object sender, EventArgs e)
    {
        if (!BuildCore.IsValidVersion(versionBox.Text)) { Status("رقم الإصدار غلط. اكتبه زي 1.0.0", false); ShowSection(5); versionBox.Focus(); return; }
        if (!LicenceSettingsOk()) return;
        BuildCore.AppVersion = versionBox.Text.Trim();
        if (appKind != AppKind.Link) { BuildBundle(); return; }
        try
        {
            string url = urlBox.Text.Trim();
            if (url.Length == 0) { Status("اكتب رابط الموقع الأول.", false); ShowSection(0); return; }
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) { Status("الرابط مش صحيح.", false); return; }
            if (url.Length > 500) { Status("الرابط طويل أوي.", false); return; }
            if (currentLogo == null) { Status("اختار صورة اللوجو الأول.", false); ShowSection(1); return; }
            string credit = creditBox.Text.Trim();
            if (credit.Length == 0) { Status("اكتب الاسم اللي يظهر في شاشة البداية.", false); ShowSection(2); return; }
            if (credit.Length > 60) { Status("الاسم طويل أوي - خليه أقل من 60 حرف.", false); ShowSection(2); return; }
            string phone = phoneBox.Text.Trim();
            if (phone.Length > 40) { Status("رقم التليفون طويل أوي.", false); ShowSection(2); return; }

            string suggested = uri.Host.Replace("www.", "") + ".exe";
            foreach (char c in Path.GetInvalidFileNameChars()) suggested = suggested.Replace(c, '-');

            string outPath;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "احفظ البرنامج فين؟";
                sfd.Filter = "برنامج ويندوز|*.exe";
                sfd.FileName = suggested;
                if (sfd.ShowDialog() != DialogResult.OK) return;
                outPath = sfd.FileName;
            }

            byte[] ico;
            if (editedLogo != null) ico = BuildCore.IcoFromImage(editedLogo);
            else if (rawIcoBytes != null) ico = rawIcoBytes;
            else ico = BuildCore.IcoFromImage(currentLogo);

            string modeCode = splashMode == SplashMode.Image ? "imag" : (splashMode == SplashMode.Site ? "site" : "logo");
            string intro = "";
            if (splashMode == SplashMode.Site)
            {
                intro = introUrlBox.Text.Trim();
                if (intro.Length == 0) { Status("اكتب لينك الموقع اللي يفتح الأول.", false); ShowSection(2); return; }
                if (!intro.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !intro.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    intro = "https://" + intro;
                }
                Uri introUri;
                if (!Uri.TryCreate(intro, UriKind.Absolute, out introUri)) { Status("لينك الموقع الأول مش صحيح.", false); return; }
                if (intro.Length > 500) { Status("لينك الموقع الأول طويل أوي.", false); return; }
            }
            byte[] splash = null;
            if (splashMode == SplashMode.Image)
            {
                if (splashImageBytes == null) { Status("اختار صورة شاشة البداية الأول.", false); ShowSection(2); return; }
                splash = splashImageBytes;
            }

            BuildCore.Generate(GetEmbeddedLauncher(), url, phone, credit, ico, outPath, modeCode, (int)secondsBox.Value, intro, splash, uri.Host);
            IconRefresh.AfterBuild(outPath);
            progBar.Value = 100; Status("تم! البرنامج اتعمل هنا: " + outPath + " - دبل كليك عليه وهيفتح الموقع.", true);
        }
        catch (Exception ex)
        {
            Status("حصلت مشكلة: " + ex.Message + " (التفاصيل في: " + BuildLogPath() + ")", false); ShowBuildError(ex);
        }
    }



    private void ShowAbout()
    {
        MessageBox.Show("شبّاك - الإصدار " + ProgramVersion + "\n\nبيحوّل موقعك (رابط، ملفات HTML، أو PHP مع قاعدة بيانات) لبرنامج ويندوز EXE واحد، من غير ما العميل يثبّت أي حاجة.\n\n" + DefaultCredit + "\nللتواصل: " + DefaultPhone + "\n\nبيشتغل على ويندوز 7 / 10 / 11.",
            "عن شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
    }

    private static string BuildLogPath()
    {
        string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shubbak-Builder");
        try { Directory.CreateDirectory(d); } catch { }
        return Path.Combine(d, "build.log");
    }

    private static void BuildLog(string line)
    {
        try
        {
            string f = BuildLogPath();
            try { if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f); } catch { }
            File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + "\r\n", Encoding.UTF8);
        }
        catch { }
    }

    private void ShowBuildError(Exception ex)
    {
        BuildLog("ERROR (Shubbak " + ProgramVersion + ", " + Environment.OSVersion + ", CLR " + Environment.Version + "): " + ex.ToString());
        try
        {
            string full = ex.ToString();
            if (full.Length > 900) full = full.Substring(0, 900) + "...";
            MessageBox.Show("حصلت مشكلة وقت الإنشاء.\n\n" + full + "\n\nالتفاصيل الكاملة اتحفظت في الملف:\n" + BuildLogPath() + "\n\nابعت الملف ده للمطوّر.",
                "شبّاك - مشكلة", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        catch { }
    }
    private int lastPct;
    private void SetProgress(int pct, string stage)
    {
        try
        {
            if (pct < lastPct && pct != 0) pct = lastPct;
            lastPct = pct; progBar.Value = pct;
            if (stage != null) { statusLabel.Text = stage; statusLabel.ForeColor = Theme.Green; }
        }
        catch { }
    }

    // Turns the builder's log lines into stage names and percentages.
    private void StageFromLog(string m)
    {
        if (m == null) return;
        if (m.StartsWith("بنزّل"))
        {
            int pc = 8;
            try { System.Text.RegularExpressions.Match mt = System.Text.RegularExpressions.Regex.Match(m, @":\s*(\d+)\s*/\s*(\d+)"); if (mt.Success) pc = 6 + (int)(20.0 * int.Parse(mt.Groups[1].Value) / Math.Max(1, int.Parse(mt.Groups[2].Value))); } catch { }
            SetProgress(pc, "(" + pc + "%) " + m); return;
        }
        if (m.StartsWith("بفك PHP")) { SetProgress(28, "(28%) بفك PHP..."); return; }
        if (m.StartsWith("بفك MariaDB")) { SetProgress(32, "(32%) بفك MariaDB (قاعدة البيانات)..."); return; }
        if (m.StartsWith("بجهز ملف التشغيل")) { SetProgress(38, "(38%) بجهز ملف التشغيل والأيقونة ومعلومات الإصدار..."); return; }
        if (m.StartsWith("بضيف ملفات الموقع")) return;
        if (m.StartsWith("بضيف PHP")) return;
        if (m.StartsWith("بضيف MariaDB")) return;
        if (m.StartsWith("بكتب الملف النهائي")) { SetProgress(88, "(88%) بكتب الملف النهائي وبجمّع كل حاجة..."); return; }
        if (m.StartsWith("بعمل ملف Setup")) { SetProgress(95, "(95%) بعمل ملف التثبيت (Setup)..."); return; }
        if (m.StartsWith("تحذير")) { statusLabel.Text = m; return; }
        statusLabel.Text = m; statusLabel.ForeColor = Theme.Green;
    }

    private bool building;
    private BundleSpec cfgSpec;

    private void ShowConfigReport(BundleSpec s)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("اتعدّل على نسخة جوه البرنامج (مجلد موقعك الأصلي ما اتلمسش):");
            sb.AppendLine();
            if (s.RuntimeWarning != null) { sb.AppendLine(s.RuntimeWarning); sb.AppendLine(); }
            if (s.ConfigChanges.Count == 0) sb.AppendLine(s.ConfigWarning ?? "مفيش تعديلات.");
            int shown = 0;
            foreach (string c in s.ConfigChanges) { if (shown++ >= 25) { sb.AppendLine("... و " + (s.ConfigChanges.Count - 25) + " تعديل كمان"); break; } sb.AppendLine("• " + c); }
            MessageBox.Show(sb.ToString(), "شبّاك - تعديلات الإعدادات", MessageBoxButtons.OK,
                s.ConfigChanges.Count == 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        catch { }
    }



    private void CenterBuild()
    {
        try
        {
            int y = Math.Max(24, (pageBuild.ClientSize.Height - buildHost.Height) / 2) - (buildScroll != null ? buildScroll.Position : 0);
            buildHost.Location = new Point(Math.Max(0, (pageBuild.ClientSize.Width - 708) / 2), y);
        }
        catch { }
    }

    private void UpdateBuildScroll()
    {
        try
        {
            if (buildScroll == null) return;
            buildScroll.SetBounds(2, 6, 12, Math.Max(20, pageBuild.ClientSize.Height - 12));
            int content = buildHost.Height + 48;
            buildScroll.SetRange(content - pageBuild.ClientSize.Height, pageBuild.ClientSize.Height);
            CenterBuild();
        }
        catch { }
    }

    private sealed class BuildWheel : IMessageFilter
    {
        private readonly BuilderForm f;
        public BuildWheel(BuilderForm form) { f = form; }
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x20A || f.pageBuild == null || !f.pageBuild.Visible || f.buildScroll == null || !f.buildScroll.Visible) return false;
            try
            {
                Point pt = f.pageBuild.PointToClient(Cursor.Position);
                if (!f.pageBuild.ClientRectangle.Contains(pt)) return false;
                Control under = Control.FromHandle(m.HWnd);
                if (under is SkinSpin || under is SkinCombo) return false;
                int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
                f.buildScroll.Position = f.buildScroll.Position - Math.Sign(delta) * 60;
                return true;
            }
            catch { return false; }
        }
    }

    private void CenterLic()
    {
        try
        {
            Point p = new Point(Math.Max(0, (pageLic.ClientSize.Width - 708) / 2), 24 - (licScrollBar != null ? licScrollBar.Position : 0));
            licHost.Location = p;
            if (devHost != null) devHost.Location = p;
        }
        catch { }
    }

    private void UpdateLicScroll()
    {
        try
        {
            if (licScrollBar == null) return;
            licScrollBar.SetBounds(2, 6, 12, Math.Max(20, pageLic.ClientSize.Height - 12));
            int content = licHost.Height + 48;
            licScrollBar.SetRange(content - pageLic.ClientSize.Height, pageLic.ClientSize.Height);
            CenterLic();
        }
        catch { }
    }

    private sealed class LicWheel : IMessageFilter
    {
        private readonly BuilderForm f;
        public LicWheel(BuilderForm form) { f = form; }
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x20A || f.pageLic == null || !f.pageLic.Visible || f.licScrollBar == null || !f.licScrollBar.Visible) return false;
            try
            {
                Point pt = f.pageLic.PointToClient(Cursor.Position);
                if (!f.pageLic.ClientRectangle.Contains(pt)) return false;
                Control under = Control.FromHandle(m.HWnd);
                if (under is SkinSpin || under is SkinCombo) return false;
                int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
                f.licScrollBar.Position = f.licScrollBar.Position - Math.Sign(delta) * 60;
                return true;
            }
            catch { return false; }
        }
    }

    private CheckBox LicCheck(string text, bool on)
    {
        CheckBox c = new SkinCheck(); c.Text = text; c.Checked = on; c.ForeColor = Theme.Text; c.RightToLeft = RightToLeft.Yes; return c;
    }

    // Shows only the controls that belong to the chosen options and stacks them in one
    // right-aligned column: label, then its field under it, then the next label.
    private void LayoutLic()
    {
        try
        {
            const int R = 676, W = 662;
            int y = 44;
            licEnable.SetBounds(360, y, 316, 24); y += 36;
            bool on = licEnable.Checked;
            foreach (Control c in new Control[] { licRDays, licRDate, licRNone, licDaysBox, licDatePick, licNoteOffline, licAfterLabel, licAfterKind, licAfterUrl, licAfterMsg, licAfterHtml, licHwidLabel, licHwidBox, licHwidRead, licAddBtn, licSaveTool, licBindCheck })
                c.Visible = false;
            foreach (Control c in new Control[] { licModeSub, licModeTrial, trialDaysBox, trialDevBox, trialPhoneBox, trialDaysLabel, trialDevLabel, trialPhoneLabel, trialNote,
                trialPreviewBtn, trialWelcomePreviewBtn,
                trialWelcomeTitleLabel, trialWelcomeTitleBox, trialWelcomeLabel, trialWelcomeBox,
                trialWelcomeSecsLabel, trialWelcomeSecs, trialVideoLabel, trialVideoBox,
                trialWelcomeModeLabel, trialWelcomeOnce, trialWelcomeAlways,
                trialEndTitleLabel, trialEndTitleBox, trialMsgLabel, trialMsgBox,
                trialWaLabel, trialWaBox, trialWaMsgLabel, trialWaMsgBox,
                bkFolderLabel, bkFolderBox, bkBrowseBtn, bkTimeLabel, bkTimeBox, bkKeepLabel, bkKeepBox,
                devMsgLabel, devMsgBox, deniedPreviewBtn })
                c.Visible = false;
            if (on)
            {
                // Mode row first: the vendor picks a subscription or a trial.
                licModeSub.SetBounds(R - 110, y, 110, 24); licModeSub.Visible = true;
                licModeTrial.SetBounds(R - 110 - 8 - 150, y, 150, 24); licModeTrial.Visible = true; y += 34;
                // The vendor's name and number and the "wrong machine" text are used by both
                // modes, so they sit above the branch.
                y = TrialField(trialDevLabel, trialDevBox, 26, y);
                y = TrialField(trialPhoneLabel, trialPhoneBox, 26, y, 300);
                y = TrialField(devMsgLabel, devMsgBox, 66, y);
                deniedPreviewBtn.SetBounds(R - 200, y, 200, 32); deniedPreviewBtn.Visible = true; y += 42;
                if (licModeTrial.Checked)
                {
                    RightLabel(trialDaysLabel, R - 230, y, 220);
                    trialDaysBox.SetBounds(R - 230 - 8 - 110, y, 110, 24); trialDaysBox.Visible = true; y += 34;
                    y = TrialField(trialWelcomeTitleLabel, trialWelcomeTitleBox, 44, y);
                    y = TrialField(trialWelcomeLabel, trialWelcomeBox, 66, y);
                    RightLabel(trialWelcomeSecsLabel, R - 230, y, 220);
                    trialWelcomeSecs.SetBounds(R - 230 - 8 - 110, y, 110, 24); trialWelcomeSecs.Visible = true; y += 34;
                    y = TrialField(trialVideoLabel, trialVideoBox, 26, y);
                    RightLabel(trialWelcomeModeLabel, 14, y, W); y += 26;
                    trialWelcomeOnce.SetBounds(R - 180, y, 180, 24); trialWelcomeOnce.Visible = true;
                    trialWelcomeAlways.SetBounds(R - 180 - 8 - 150, y, 150, 24); trialWelcomeAlways.Visible = true; y += 32;
                    y = TrialField(trialEndTitleLabel, trialEndTitleBox, 44, y);
                    y = TrialField(trialMsgLabel, trialMsgBox, 66, y);
                    y = TrialField(trialWaLabel, trialWaBox, 26, y, 300);
                    y = TrialField(trialWaMsgLabel, trialWaMsgBox, 44, y);
                    trialPreviewBtn.SetBounds(R - 190, y, 190, 32); trialPreviewBtn.Visible = true;
                    trialWelcomePreviewBtn.SetBounds(R - 190 - 8 - 190, y, 190, 32); trialWelcomePreviewBtn.Visible = true;
                    y += 42;
                    RightLabel(trialNote, 14, y, W); y += 36;
                }
                else
                {
                licRDays.SetBounds(480, y, 196, 24); licRDays.Visible = true;
                licDaysBox.SetBounds(356, y, 110, 24); licDaysBox.Visible = licRDays.Checked; y += 32;
                licRDate.SetBounds(480, y, 196, 24); licRDate.Visible = true;
                licDatePick.SetBounds(340, y, 126, 24); licDatePick.Visible = licRDate.Checked; y += 32;
                licRNone.SetBounds(480, y, 196, 24); licRNone.Visible = true; y += 44;

                RightLabel(licHwidLabel, 14, y, W); y += 24;
                licHwidBox.SetBounds(14, y, W, 30); licHwidBox.Visible = true; y += 40;
                // Buttons under the field, right to left: read this machine, add another device.
                licHwidRead.SetBounds(R - 150, y, 150, 32); licHwidRead.Visible = true;
                licAddBtn.SetBounds(R - 150 - 8 - 130, y, 130, 32); licAddBtn.Visible = true;
                licSaveTool.SetBounds(R - 150 - 8 - 130 - 8 - 160, y, 160, 32); licSaveTool.Visible = true;
                y += 44;
                licBindCheck.SetBounds(300, y, 376, 24); licBindCheck.Visible = true; y += 34;
                RightLabel(licNoteOffline, 14, y, W); y += 36;

                RightLabel(licAfterLabel, 14, y, W); y += 24;
                licAfterKind.SetBounds(R - 210, y, 210, 26); licAfterKind.Visible = true; y += 38;
                if (licAfterKind.SelectedIndex == 0) { licAfterUrl.SetBounds(14, y, W, 26); licAfterUrl.Visible = true; y += 34; }
                else if (licAfterKind.SelectedIndex == 1) { licAfterHtml.SetBounds(14, y, W, 60); licAfterHtml.Visible = true; y += 66; }
                else { licAfterMsg.SetBounds(14, y, W, 70); licAfterMsg.Visible = true; y += 76; }
                }
                // Backup presets: the same two fields for a subscription or a trial build.
                RightLabel(bkFolderLabel, 14, y, W); y += 24;
                bkFolderBox.SetBounds(14, y, W - 100, 26); bkFolderBox.Visible = true;
                bkBrowseBtn.SetBounds(14 + W - 92, y, 92, 26); bkBrowseBtn.Visible = true; y += 34;
                RightLabel(bkTimeLabel, R - 230, y, 220);
                bkTimeBox.SetBounds(R - 230 - 8 - 110, y, 110, 24); bkTimeBox.Visible = true; y += 34;
                RightLabel(bkKeepLabel, R - 380, y, 370);
                bkKeepBox.SetBounds(R - 380 - 8 - 110, y, 110, 24); bkKeepBox.Visible = true; y += 34;
            }
            licCard.SetBounds(0, 66, 690, y + 14);
            int sy = 40;
            licOutKind.SetBounds(420, sy, 250, 24); sy += 38;
            bool setup = licOutKind.SelectedIndex >= 1;
            licNameLabel.Visible = licSetupName.Visible = licDesk.Visible = licMenu.Visible = licUninst.Visible = setup;
            if (setup)
            {
                licNameLabel.Location = new Point(14, sy + 2); licSetupName.SetBounds(380, sy, 290, 24); sy += 34;
                licDesk.SetBounds(440, sy, 230, 24); sy += 26; licMenu.SetBounds(440, sy, 230, 24); sy += 26; licUninst.SetBounds(300, sy, 370, 24); sy += 28;
            }
            setCard.SetBounds(0, 66 + y + 14 + 14, 690, sy + 12);
            licHost.Height = setCard.Bottom + 24;
            licCard.Invalidate(); setCard.Invalidate(); UpdateLicScroll();
        }
        catch { }
    }

    private const int MaxDevices = 10;

    // Writes the Shubbak-HWID.exe embedded in this EXE to the desktop (or next to this EXE
    // when there is no desktop), so the vendor can send it to a customer.
    private void SaveHwidTool()
    {
        try
        {
            using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("hwidtool.exe"))
            {
                if (res == null)
                {
                    MessageBox.Show("أداة البصمة مش مدمجة في النسخة دي.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                    return;
                }
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = AppDomain.CurrentDomain.BaseDirectory;
                string path = Path.Combine(dir, "Shubbak-HWID.exe");
                if (File.Exists(path)) File.Delete(path);
                using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) res.CopyTo(fs);
                MessageBox.Show("أداة البصمة اتحفظت هنا:\n" + path + "\n\nابعت الملف ده للعميل، وهو يشغّله ويقرالك الرقم (أو يشغّله بـ--copy فينسخه).", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("مقدرتش أحفظ الأداة: " + ex.Message, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
    }

    private Button LicMiniButton(string text)
    {
        Button b = new Button();
        b.Text = text; b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Theme.Blue; b.FlatAppearance.BorderSize = 1;
        b.BackColor = Color.FromArgb(9, 26, 47); b.ForeColor = Theme.BlueLight;
        b.Font = Theme.F(9f, FontStyle.Bold); b.Cursor = Cursors.Hand; b.RightToLeft = RightToLeft.Yes;
        return b;
    }

    private void UpdateDeviceLabel()
    {
        if (licHwidLabel == null || licDevList == null) return;
        int n = licDevList.Items.Count;
        licHwidLabel.Text = "أجهزة العميل المسجّلة (Hardware ID) — " + n + " من " + MaxDevices;
        // Step 6 shows the numbers themselves in its one field.
        StringBuilder all = new StringBuilder();
        foreach (object o in licDevList.Items) { if (all.Length > 0) all.Append(", "); all.Append(o); }
        if (licHwidBox != null) licHwidBox.Text = all.ToString();
        if (devTitle != null) devTitle.Text = "الجهاز رقم " + Math.Min(n + 1, MaxDevices) + " من " + MaxDevices;
    }

    private void LayoutDev()
    {
        try
        {
            const int R = 676, W = 662;
            int y = 44;
            devBox.SetBounds(14, y, W, 30); y += 40;
            devReadBtn.SetBounds(R - 150, y, 150, 32);
            devAddBtn.SetBounds(R - 150 - 8 - 120, y, 120, 32);
            devBackBtn.SetBounds(R - 150 - 8 - 120 - 8 - 130, y, 130, 32);
            y += 44;
            licDevList.SetBounds(14, y, W, 96); y += 104;
            licDelBtn.SetBounds(R - 130, y, 130, 32); y += 44;
            RightLabel(devHint, 14, y, W); y += 30;
            devCard.SetBounds(0, 66, 690, y + 14);
            devHost.Height = devCard.Bottom + 24;
        }
        catch { }
    }

    private void ShowDevPage(bool on)
    {
        try
        {
            devHost.Visible = on;
            licHost.Visible = !on;
            if (on)
            {
                LayoutDev();
                UpdateDeviceLabel();
                devBox.Text = "";
                devBox.Focus();
                CenterLic();
            }
        }
        catch { }
    }

    // Adds one machine to the licence. Quiet=true shows the reason when the ID is bad.
    private void AddDevice(string raw, bool complain)
    {
        string id = Fingerprint.Format(Fingerprint.Normalize(raw));
        string reason = "";
        if (Fingerprint.Normalize(raw).Length == 0) reason = "اكتب رقم الجهاز أو الصقه الأول، أو دوس «بصمة الجهاز ده».";
        else if (!Fingerprint.Valid(raw)) reason = "الرقم مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو.";
        else if (licDevList.Items.Contains(id)) reason = "الرقم ده مضاف بالفعل.";
        else if (licDevList.Items.Count >= MaxDevices) reason = "الحد الأقصى " + MaxDevices + " أجهزة للاشتراك الواحد.";
        if (reason.Length > 0)
        {
            if (complain) MessageBox.Show(reason, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            return;
        }
        licDevList.Items.Add(id);
        if (devBox != null) devBox.Text = "";
        UpdateDeviceLabel();
    }

    private List<string> DeviceIds()
    {
        List<string> ids = new List<string>();
        if (licDevList == null) return ids;
        foreach (object o in licDevList.Items)
        {
            string n = Fingerprint.Normalize(o as string);
            if (n.Length > 0 && !ids.Contains(n)) ids.Add(n);
        }
        return ids;
    }

    // A label that fills the card width and reads from the right edge, so every label in
    // the column starts at the same place as the fields under it.
    private static void RightLabel(Label l, int x, int y, int w)
    {
        if (l == null) return;
        l.AutoSize = false;
        l.SetBounds(x, y, w, 22);
        l.TextAlign = ContentAlignment.MiddleRight;
        l.Visible = true;
    }

    // The developer's name, number and the "wrong machine" message: used by the trial
    // screens and by the device check in a subscription build.
    private string WhoCfgLines()
    {
        StringBuilder b = new StringBuilder();
        b.Append("trialdev=" + CfgLine(trialDevBox.Text) + "\r\n");
        b.Append("trialphone=" + CfgLine(trialPhoneBox.Text) + "\r\n");
        b.Append("devicemsg=" + CfgLine(devMsgBox.Text) + "\r\n");
        return b.ToString();
    }

    // The optional backup presets, empty when the vendor leaves them blank.
    private string BackupCfgLines()
    {
        StringBuilder b = new StringBuilder();
        string dir = CfgLine(bkFolderBox.Text);
        string time = CfgLine(bkTimeBox.Text);
        if (dir.Length > 0) b.Append("bkfolder=" + dir + "\r\n");
        if (time.Length > 0) b.Append("bktime=" + time + "\r\n");
        b.Append("bkkeep=" + (int)bkKeepBox.Value + "\r\n");
        return b.ToString();
    }

    // One cfg line: no newlines, trimmed.
    private static string CfgLine(string text)
    {
        return (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    }

    // One labelled trial field: the label line, then the box. Returns the next y.
    private int TrialField(Label label, Control box, int height, int y, int width = 0)
    {
        const int W = 662, R = 676;
        RightLabel(label, 14, y, W);
        y += 24;
        box.SetBounds(width > 0 ? R - width : 14, y, width > 0 ? width : W, height);
        box.Visible = true;
        return y + height + 8;
    }

    // A trial text field: multiline and wide, exactly as the vendor typed it.
    private TextBox TrialBox(string text, int height)
    {
        TextBox b = new TextBox();
        b.Multiline = height > 0;
        b.RightToLeft = RightToLeft.Yes;
        b.BackColor = Theme.Field;
        b.ForeColor = Theme.Text;
        b.BorderStyle = BorderStyle.FixedSingle;
        b.Text = text ?? "";
        licCard.Controls.Add(b);
        return b;
    }

    // The trial screens take every word from these fields, so what is previewed is what the
    // customer sees.
    private Shubbak.Design.TrialCopy TrialCopyFromPage()
    {
        Shubbak.Design.TrialCopy c = new Shubbak.Design.TrialCopy();
        c.WelcomeTitle = CfgLine(trialWelcomeTitleBox.Text);
        c.WelcomeText = CfgLine(trialWelcomeBox.Text);
        c.WelcomeSeconds = (int)trialWelcomeSecs.Value;
        c.VideoUrl = CfgLine(trialVideoBox.Text);
        c.EndTitle = CfgLine(trialEndTitleBox.Text);
        c.EndText = CfgLine(trialMsgBox.Text);
        c.DevName = CfgLine(trialDevBox.Text);
        c.DevPhone = CfgLine(trialPhoneBox.Text);
        c.DeniedText = CfgLine(devMsgBox.Text);
        c.WhatsApp = CfgLine(trialWaBox.Text);
        c.WhatsAppText = CfgLine(trialWaMsgBox.Text);
        return c;
    }

    private void PreviewTrialWelcome() { Shubbak.Design.TrialScreen.Welcome(TrialCopyFromPage()); }
    private void PreviewTrialScreen() { Shubbak.Design.TrialScreen.Ended(TrialCopyFromPage(), null); }

    private string BuildLicenseCfg(BundleSpec s)
    {
        StringBuilder b = new StringBuilder();
        if (licEnable != null && licEnable.Checked)
        {
            b.Append("lic=1\r\n");
            if (licModeTrial.Checked)
            {
                // Trial build: no machine binding at all. Every word the customer reads is
                // written here from step 6.
                b.Append("licexp=none\r\n");
                b.Append("trial=1\r\n");
                b.Append("trialdays=" + (int)trialDaysBox.Value + "\r\n");
                b.Append(WhoCfgLines());
                b.Append("trialwelcometitle=" + CfgLine(trialWelcomeTitleBox.Text) + "\r\n");
                b.Append("trialwelcome=" + CfgLine(trialWelcomeBox.Text) + "\r\n");
                b.Append("trialwelcomesecs=" + (int)trialWelcomeSecs.Value + "\r\n");
                b.Append("trialwelcomemode=" + (trialWelcomeAlways.Checked ? "always" : "once") + "\r\n");
                string vid = CfgLine(trialVideoBox.Text);
                if (vid.Length > 0) b.Append("trialvideo=" + vid + "\r\n");
                b.Append("trialendtitle=" + CfgLine(trialEndTitleBox.Text) + "\r\n");
                b.Append("trialmsg=" + CfgLine(trialMsgBox.Text) + "\r\n");
                b.Append("trialwa=" + CfgLine(trialWaBox.Text) + "\r\n");
                b.Append("trialwamsg=" + CfgLine(trialWaMsgBox.Text) + "\r\n");
                b.Append(BackupCfgLines());
                return b.ToString();
            }
            b.Append("licexp=" + (licRDays.Checked ? "days" : licRDate.Checked ? "date" : "none") + "\r\n");
            b.Append("licdays=" + (int)licDaysBox.Value + "\r\n");
            b.Append("licdate=" + licDatePick.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "\r\n");
            // Every licensed machine, comma-separated. The app opens on any of them.
            List<string> ids = DeviceIds();
            if (ids.Count > 0) b.Append("lichwid=" + string.Join(",", ids.ToArray()) + "\r\n");
            if (licBindCheck.Checked) b.Append("licbind=1\r\n");
            if (licAfterKind.SelectedIndex == 0) { string t = licAfterUrl.Text.Trim(); if (t.Length > 0 && !t.StartsWith("http", StringComparison.OrdinalIgnoreCase)) t = "https://" + t; b.Append("afterkind=url\r\nafterurl=" + t + "\r\n"); }
            else if (licAfterKind.SelectedIndex == 1 && File.Exists(licAfterHtml.Text)) b.Append("afterkind=html\r\nafterhtml64=" + Convert.ToBase64String(File.ReadAllBytes(licAfterHtml.Text)) + "\r\n");
            else b.Append("afterkind=msg\r\naftermsg=" + licAfterMsg.Text.Trim().Replace("\r", " ").Replace("\n", " ") + "\r\n");
            b.Append(WhoCfgLines());
            b.Append(BackupCfgLines());
        }
        return b.ToString();
    }


    private void BuildBundle()
    {
        try
        {
            if (building) return;
            string folder = folderBox.Text.Trim();
            if (folder.Length == 0 || !Directory.Exists(folder)) { Status("اختار مجلد الموقع الأول.", false); ShowSection(1); return; }
            if (folder != lastScanFolder) AutoDetectFolder();
            bool php = appKind == AppKind.Php;
            if (!php && !File.Exists(Path.Combine(folder, "index.html")) && !File.Exists(Path.Combine(folder, "index.htm")))
            { Status("المجلد مفيهوش index.html.", false); ShowSection(1); return; }
            if (php && !File.Exists(Path.Combine(folder, "index.php")) && !File.Exists(Path.Combine(folder, "index.html")) && !File.Exists(Path.Combine(folder, "public", "index.php")))
            { Status("المجلد مفيهوش index.php.", false); ShowSection(1); return; }
            if (currentLogo == null) { Status("اختار صورة اللوجو الأول.", false); ShowSection(3); return; }
            string credit = creditBox.Text.Trim();
            if (credit.Length == 0 || credit.Length > 60) { Status("اكتب الاسم (أقل من 60 حرف).", false); ShowSection(4); return; }
            string phone = phoneBox.Text.Trim();
            if (phone.Length > 40) { Status("رقم التليفون طويل أوي.", false); ShowSection(4); return; }
            string sql = null, dbName = "app", dbUser = "root", dbPass = "";
            bool useDb = false;
            if (php)
            {
                sql = sqlBox.Text.Trim();
                if (sql.Length > 0 && !File.Exists(sql)) { Status("ملف SQL مش موجود.", false); ShowSection(1); return; }
                useDb = sql.Length > 0 || dbNameBox.Text.Trim().Length > 0 || (lastScan != null && lastScan.HasDb);
                dbName = dbNameBox.Text.Trim(); dbUser = dbUserBox.Text.Trim(); dbPass = dbPassBox.Text;
                if (useDb && dbName.Length == 0)
                {
                    string guess = (lastScan != null && lastScan.DbName.Length > 0) ? lastScan.DbName : new DirectoryInfo(folder).Name;
                    StringBuilder only = new StringBuilder();
                    foreach (char c in guess) if (char.IsLetterOrDigit(c) || c == '_') only.Append(c);
                    dbName = only.Length > 0 ? only.ToString().ToLowerInvariant() : "app";
                    dbNameBox.Text = dbName;
                }
                if (useDb)
                {
                    foreach (char c in dbName) if (!(char.IsLetterOrDigit(c) || c == '_')) { Status("اسم القاعدة حروف وأرقام و _ بس.", false); ShowSection(1); return; }
                    if (dbName.Length == 0) { Status("اكتب اسم القاعدة.", false); ShowSection(1); return; }
                    if (dbUser.Length == 0) dbUser = "root";
                    foreach (char c in dbUser) if (!(char.IsLetterOrDigit(c) || c == '_')) { Status("اسم المستخدم حروف وأرقام و _ بس.", false); ShowSection(1); return; }
                    if (dbPass.IndexOfAny(new[] { '\'', '\\', '"', '`' }) >= 0) { Status("الباسورد مينفعش فيه ' \\ \" `", false); ShowSection(1); return; }
                }
            }
            string phpCustom = php ? phpDirBox.Text.Trim() : "", mariaCustom = (php && useDb) ? mariaDirBox.Text.Trim() : "";
            if (php)
            {
                string fixedPhp = Runtimes.FindPhpDir(phpCustom);
                if (phpCustom.Length > 0 && fixedPhp == null)
                {
                    Status("خانة \"مجلد PHP جاهز\" فيها مسار مفيهوش php.exe (" + phpCustom + "). امسحها لو عايز تحميل تلقائي، أو اختار مجلد php الصح.", false);
                    ShowSection(2); phpDirBox.Focus(); return;
                }
                if (fixedPhp != null) phpCustom = fixedPhp;
                string fixedMaria = Runtimes.FindMariaDir(mariaCustom);
                if (mariaCustom.Length > 0 && fixedMaria == null)
                {
                    Status("خانة \"مجلد MariaDB جاهز\" فيها مسار مفيهوش bin\\mysqld.exe (" + mariaCustom + "). امسحها لو عايز تحميل تلقائي.", false);
                    ShowSection(2); mariaDirBox.Focus(); return;
                }
                if (fixedMaria != null) mariaCustom = fixedMaria;
            }
            if (licEnable.Checked && licModeTrial.Checked)
            {
                if ((int)trialDaysBox.Value < 1) { Status("اكتب مدة التجربة بالأيام (يوم واحد على الأقل) في صفحة الاشتراك.", false); ShowSection(6); return; }
                if (trialDevBox.Text.Trim().Length == 0) { Status("اكتب اسم المطوّر اللي هيظهر في رسالة انتهاء التجربة.", false); ShowSection(6); return; }
                if (trialPhoneBox.Text.Trim().Length == 0) { Status("اكتب رقم المطوّر اللي هيظهر في رسالة انتهاء التجربة.", false); ShowSection(6); return; }
                if (trialMsgBox.Text.Trim().Length == 0) { Status("اكتب نص رسالة انتهاء التجربة.", false); ShowSection(6); return; }
                if (trialWelcomeBox.Text.Trim().Length == 0) { Status("اكتب نص شاشة الترحيب اللي تظهر أول فتحة.", false); ShowSection(6); return; }
                if ((int)trialWelcomeSecs.Value < 1) { Status("مدة ظهور شاشة الترحيب لازم ثانية واحدة على الأقل.", false); ShowSection(6); return; }
                string vu = trialVideoBox.Text.Trim();
                if (vu.Length > 0 && !vu.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { Status("لينك الفيديو لازم يبدأ بـ http أو https.", false); ShowSection(6); return; }
            }
            if (licEnable.Checked && !licModeTrial.Checked)
            {
                if (licAfterKind.SelectedIndex == 0 && licAfterUrl.Text.Trim().Length == 0) { Status("اكتب الرابط اللي يفتح بعد انتهاء الاشتراك (مثال: https://yoursite.com/renew) في صفحة الاشتراك.", false); ShowSection(6); return; }
                if (licAfterKind.SelectedIndex == 2 && licAfterMsg.Text.Trim().Length == 0) { Status("اكتب رسالة انتهاء الاشتراك في صفحة الاشتراك.", false); ShowSection(6); return; }
            }
            if (php && phpVersion.StartsWith("7."))
            {
                string p8 = PhpScan.FindPhp8Only(folder);
                if (p8 != null && MessageBox.Show("المشروع شكله بيستعمل كود PHP 8 (" + p8 + ") وإنت مختار محرك PHP " + phpVersion + ". على النسخة دي هيطلع خطأ 500 أو Parse error.\n\nالأفضل ترجع لصفحة المحرك وتختار PHP 8.2 (مش بيشتغل على ويندوز 7).\n\nتكمل بـ PHP " + phpVersion + " برضه؟", "شبّاك - نسخة PHP", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) != DialogResult.Yes)
                { Status("غيّر محرك PHP لـ 8.2 من صفحة المحرك وادوس إنشاء تاني.", false); ShowSection(2); return; }
            }
            string suggested = new DirectoryInfo(folder).Name;
            if (suggested.Length == 0) suggested = "app";
            foreach (char c in Path.GetInvalidFileNameChars()) suggested = suggested.Replace(c, '-');
            string outPath;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "احفظ البرنامج فين؟";
                sfd.Filter = "برنامج ويندوز|*.exe";
                sfd.FileName = suggested + ".exe";
                if (sfd.ShowDialog() != DialogResult.OK) return;
                outPath = sfd.FileName;
            }
            try
            {
                string fa = Path.GetFullPath(folder).TrimEnd('\\') + "\\", oa = Path.GetFullPath(outPath);
                if (oa.StartsWith(fa, StringComparison.OrdinalIgnoreCase) && MessageBox.Show("المكان اللي اخترته جوه مجلد الموقع نفسه.\nهستبعد الملف الناتج وأي نسخ قديمة منه من البرنامج تلقائي، بس الأفضل تحفظه برّه المجلد.\n\nتحفظه برّه المجلد؟", "شبّاك", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) == DialogResult.Yes) { Status("اختار مكان حفظ برّه مجلد الموقع وادوس إنشاء تاني.", false); return; }
            }
            catch { }
            byte[] ico;
            if (editedLogo != null) ico = BuildCore.IcoFromImage(editedLogo);
            else if (rawIcoBytes != null) ico = rawIcoBytes;
            else ico = BuildCore.IcoFromImage(currentLogo);
            string modeCode = splashMode == SplashMode.Image ? "imag" : "logo";
            byte[] splash = null;
            if (splashMode == SplashMode.Image)
            {
                if (splashImageBytes == null) { Status("اختار صورة شاشة البداية الأول.", false); ShowSection(4); return; }
                splash = splashImageBytes;
            }
            int secs = (int)secondsBox.Value;
            string phpVer = phpVersion;
            bool wantBrowser = embedBrowser.Checked;
            Runtimes.Win7 = phpVer.StartsWith("7.");
            if (licEnable.Checked && licAfterKind.SelectedIndex == 1 && !File.Exists(licAfterHtml.Text)) { Status("اختار ملف HTML بتاع صفحة انتهاء الاشتراك.", false); ShowSection(6); return; }
            if (licEnable.Checked)
            {
                // A number typed on the add page but not added yet counts: add it first.
                if (devBox != null && devBox.Text.Trim().Length > 0) AddDevice(devBox.Text, false);
                if (devBox != null && devBox.Text.Trim().Length > 0) { Status("الـHardware ID اللي في الخانة مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو، وبعدين دوس «إضافة».", false); ShowSection(6); return; }
                foreach (string id in DeviceIds())
                    if (!Fingerprint.Valid(id)) { Status("في رقم في القايمة مش مظبوط: " + id, false); ShowSection(6); return; }
            }
            int outKind = licOutKind.SelectedIndex; string setupName = licSetupName.Text.Trim(); bool lDesk = licDesk.Checked, lMenu = licMenu.Checked, lUn = licUninst.Checked;
            string licCfgText = BuildLicenseCfg(null);
            if (lanCheck != null && lanCheck.Checked)
            {
                licCfgText += "lan=1\r\nlanport=" + (int)lanPortBox.Value + "\r\nlanauto=" + (lanAutoCheck.Checked ? "1" : "0") + "\r\n";
                if (lanPassBox.Text.Length > 0)
                {
                    using (System.Security.Cryptography.SHA256 sh = System.Security.Cryptography.SHA256.Create())
                    {
                        StringBuilder hx = new StringBuilder();
                        foreach (byte hb in sh.ComputeHash(Encoding.UTF8.GetBytes(lanPassBox.Text))) hx.Append(hb.ToString("x2"));
                        licCfgText += "lanhash=" + hx + "\r\n";
                    }
                }
            }
            byte[] launcher = GetEmbeddedLauncher("BundleApp.exe");
            building = true;
            buildButton.Enabled = false;
            lastPct = 0; SetProgress(2, "(2%) بدأت الإنشاء...");
            System.Threading.Thread t = new System.Threading.Thread(delegate ()
            {
                string err = null; Exception errEx = null;
                Action<string> log = delegate (string m) { BuildLog(m); try { BeginInvoke((Action)delegate { StageFromLog(m); }); } catch { } };
                try
                {
                    BundleSpec s = new BundleSpec(); cfgSpec = s;
                    s.Kind = php ? "php" : "static";
                    s.WwwDir = folder;
                    s.ExtraCfg = licCfgText;
                    if (wantBrowser) s.BrowserDir = Runtimes.EnsureFirefox(log);
                    s.DbName = dbName; s.DbUser = dbUser; s.DbPass = dbPass; s.RewriteConfig = php && useDb;
                    if (php)
                    {
                        s.PhpDir = Runtimes.EnsurePhp(phpVer, phpCustom, log);
                        if (useDb) s.MariaDir = Runtimes.EnsureMaria(mariaCustom, log);
                        s.SqlFile = string.IsNullOrEmpty(sql) ? null : sql;
                        s.CaFile = Runtimes.EnsureCa(log);
                    }
                    string appOut = outKind == 1 ? outPath + ".app.tmp" : outPath;
                    DateTime packStart = DateTime.MinValue;
                    BundleBuilder.Progress = delegate (long d, long tot)
                    {
                        if (packStart == DateTime.MinValue) packStart = DateTime.UtcNow;
                        double f = tot > 0 ? Math.Min(1.0, (double)d / tot) : 0;
                        int pc = 40 + (int)(46 * f);
                        double el = (DateTime.UtcNow - packStart).TotalSeconds;
                        string eta = "";
                        if (f > 0.04 && el > 2) { int rem = (int)Math.Ceiling(el * (1 - f) / f); eta = rem >= 60 ? " - باقي حوالي " + (rem / 60) + " دقيقة" : " - باقي حوالي " + rem + " ثانية"; }
                        string txt = "(" + pc + "%) بنسخ وبضغط الملفات: " + (d / 1048576) + " من " + (tot / 1048576) + " ميجا" + eta;
                        try { BeginInvoke((Action)delegate { SetProgress(pc, txt); }); } catch { }
                    };
                    BundleBuilder.Build(launcher, s, phone, credit, ico, appOut, modeCode, secs, splash, log);
                    BundleBuilder.Progress = null;
                    if (outKind >= 1)
                    {
                        log("بعمل ملف Setup...");
                        string nm = setupName.Length > 0 ? setupName : suggested;
                        string setupPath = outKind == 1 ? outPath : Path.Combine(Path.GetDirectoryName(outPath), Path.GetFileNameWithoutExtension(outPath) + "-Setup.exe");
                        SetupBuilder.Make(GetEmbeddedLauncher("SetupApp.exe"), appOut, setupPath, nm, s.Id, BuildCore.AppVersion, credit, lDesk, lMenu, lUn, ico);
                        if (outKind == 1) { try { File.Delete(appOut); } catch { } }
                    }
                    IconRefresh.AfterBuild(outPath);
                }
                catch (Exception ex) { err = ex.Message; errEx = ex; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        building = false;
                        buildButton.Enabled = true;
                        if (err != null) { Status("حصلت مشكلة: " + err + " (التفاصيل في: " + BuildLogPath() + ")", false); if (errEx != null) ShowBuildError(errEx); }
                        else { progBar.Value = 100; lastPct = 100; Status("تم! البرنامج اتعمل هنا: " + outPath + " (" + (new FileInfo(outPath).Length / 1048576) + " ميجا)", true); }
                        if (cfgSpec != null && cfgSpec.RewriteConfig) ShowConfigReport(cfgSpec);
                        if (cfgSpec != null && cfgSpec.RuntimeWarning != null) { try { MessageBox.Show(cfgSpec.RuntimeWarning, "شبّاك - تنبيه مهم", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); } catch { } }
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }
        catch (Exception ex)
        {
            building = false;
            buildButton.Enabled = true;
            Status("حصلت مشكلة: " + ex.Message + " (التفاصيل في: " + BuildLogPath() + ")", false); ShowBuildError(ex);
        }
    }

    private void Status(string msg, bool ok)
    {
        try
        {
            statusLabel.Text = msg;
            statusLabel.ForeColor = ok ? Theme.Green : Theme.Red;
        }
        catch { }
    }

    // The form handles the drop message itself as well, so the fallback keeps
    // working even if a child control's hook is ever lost.
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == DropKit.WM_DROPFILES)
        {
            string[] files = null;
            try
            {
                files = DropKit.ReadFiles(m.WParam);
                DropKit.Log("WM_DROPFILES on the form -> " + files.Length + " item(s)");
            }
            catch { }
            DropKit.Finish(m.WParam);
            if (files != null && files.Length > 0)
            {
                try { RouteDrop(this, files); } catch { }
            }
            return;
        }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (editedLogo != null) { try { editedLogo.Dispose(); } catch { } }
            if (currentLogo != null) { try { currentLogo.Dispose(); } catch { } }
            if (splashThumb != null) { try { splashThumb.Dispose(); } catch { } }
        }
        base.Dispose(disposing);
    }

    private static byte[] GetEmbeddedLauncher() { return GetEmbeddedLauncher("SiteApp.exe"); }

    private static byte[] GetEmbeddedLauncher(string resName)
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        using (Stream s = asm.GetManifestResourceStream(resName))
        {
            if (s == null) throw new IOException("ملف التشغيل الداخلي مش موجود.");
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }
}
