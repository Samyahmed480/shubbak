using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Windows.Forms;

// In-app illustrated guide: how the license server works. Paged, with a small animation per page.
internal sealed class ServerGuideForm : Form
{
    private readonly string serverPhp;
    private int page;
    private float tick;
    private readonly Panel stage;
    private readonly Button next, prev, close, saveBtn, openBtn;
    private readonly Label saved, titleLbl, subLbl, bodyLbl;
    private readonly Timer anim;
    private string savedPath;
    public const int PageCount = 6;
    internal static readonly Color Bg = Color.FromArgb(5, 14, 27), Card = Color.FromArgb(11, 27, 49), Line = Color.FromArgb(23, 48, 79),
        Txt = Color.FromArgb(242, 247, 255), Mut = Color.FromArgb(147, 169, 199), Blue = Color.FromArgb(41, 163, 255),
        Orange = Color.FromArgb(255, 106, 26), Green = Color.FromArgb(53, 208, 127), Red = Color.FromArgb(255, 107, 107);

    private static readonly string[] Titles = {
        "ليه محتاج سيرفر؟",
        "الفكرة في 3 خطوات",
        "الخطوة 1: ارفع الملف على استضافتك",
        "الخطوة 2: حط الرابط في شبّاك",
        "إزاي حد الأجهزة بيشتغل",
        "الحدود (بصراحة)" };

    private static readonly string[] Bodies = {
        "من غير سيرفر، كل جهاز بيشتغل لوحده ومحدش يعرف إن البرنامج اتنسخ على جهاز تاني.\nعلشان تحدد عدد الأجهزة (2 أو 5 مثلًا) لازم يكون فيه \"دفتر مشترك\" على الإنترنت بيسجّل الأجهزة.\nالدفتر ده هو ملف license-server.php اللي بتحطه على استضافتك.",
        "كل ما البرنامج يفتح عند العميل، بيسأل السيرفر: \"الجهاز ده مسموح؟\"\nالسيرفر يرد ok=1 فالبرنامج يفتح، أو ok=0 فالبرنامج يتقفل ويظهر للعميل رسالة انتهاء الاشتراك اللي اخترتها.",
        "1) دوس زرار \"احفظ license-server.php\" تحت.\n2) ادخل لوحة الاستضافة (File Manager) أو FTP وارفع الملف في مجلد الموقع، مثلًا public_html.\n3) لازم الاستضافة تدعم PHP (أي استضافة عادية بتدعمه). اسم الملف تقدر تغيّره.",
        "افتح الرابط في المتصفح: لو ظهرت كلمة ok=0 و reason=bad يبقى السيرفر شغال تمام (طبيعي لأنك ما بعتّش بيانات).\nلو ظهر خطأ 404 أو ظهر كود PHP يبقى الرفع غلط.\nبعدها انسخ نفس الرابط والصقه في خانة السيرفر في صفحة \"الاشتراك والتثبيت\" في شبّاك.",
        "كل جهاز له بصمة (من رقم ويندوز واسم الجهاز). السيرفر بيسجّل البصمات في ملف licenses.json جنب الملف.\nلما العدد يوصل للحد اللي كتبته، أي جهاز جديد بيترفض. الأجهزة المسجّلة بتفضل شغالة.\nلتحرير مكان جهاز: امسح بصمته من licenses.json. وتقدر تحدد تاريخ انتهاء من السيرفر بتعديل $EXPIRES في الملف." ,
        "• لازم إنترنت وقت أول تشغيل. بعدها لو السيرفر وقع، البرنامج بيشتغل 3 أيام سماح بعد آخر تحقق ناجح.\n• ده بيمنع النسخ العادي، لكنه مش حماية مطلقة: شخص خبير ممكن يكسره.\n• لو العميل فرمت ويندوز أو غيّر اسم الجهاز، بيتحسب جهاز جديد.\n• لو الاستضافة وقفت أو الرابط اتغيّر، العملاء هيتقفلوا بعد مدة السماح.\n• خد نسخة احتياطية من licenses.json، وفضّل رابط HTTPS." };

    public ServerGuideForm(string php)
    {
        serverPhp = php;
        Text = "إزاي يشتغل السيرفر - شبّاك";
        ClientSize = new Size(780, 600);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = Bg; RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
        DoubleBuffered = true;
        stage = new Panel(); stage.SetBounds(0, 0, 780, 530); stage.BackColor = Bg;
        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(stage, true, null);
        stage.Paint += PaintStage;
        Controls.Add(stage);

        titleLbl = new Label(); titleLbl.SetBounds(30, 16, 720, 44); titleLbl.Font = new Font("Segoe UI", 17f, FontStyle.Bold); titleLbl.ForeColor = Txt; titleLbl.BackColor = Color.Transparent; titleLbl.RightToLeft = RightToLeft.Yes; titleLbl.TextAlign = ContentAlignment.MiddleRight;
        subLbl = new Label(); subLbl.SetBounds(30, 62, 720, 22); subLbl.Font = new Font("Segoe UI", 9f); subLbl.ForeColor = Mut; subLbl.BackColor = Color.Transparent; subLbl.RightToLeft = RightToLeft.Yes; subLbl.TextAlign = ContentAlignment.MiddleRight;
        bodyLbl = new Label(); bodyLbl.Font = new Font("Segoe UI", 10.5f); bodyLbl.ForeColor = Txt; bodyLbl.BackColor = Color.Transparent; bodyLbl.RightToLeft = RightToLeft.Yes; bodyLbl.TextAlign = ContentAlignment.TopRight;
        stage.Controls.Add(titleLbl); stage.Controls.Add(subLbl); stage.Controls.Add(bodyLbl);
        saveBtn = Btn("حفظ ملف السيرفر", 560, 392, 190, true); saveBtn.Click += delegate { SaveFile(false); };
        openBtn = Btn("افتح مكان الملف", 360, 392, 170, false); openBtn.Click += delegate { SaveFile(true); };
        saved = new Label(); saved.SetBounds(30, 428, 720, 22); saved.ForeColor = Green; saved.Font = new Font("Segoe UI", 9f); saved.BackColor = Color.Transparent; saved.RightToLeft = RightToLeft.Yes;
        stage.Controls.Add(saveBtn); stage.Controls.Add(openBtn); stage.Controls.Add(saved);

        prev = Btn("السابق", 640, 540, 110, false); prev.Click += delegate { Go(page - 1); };
        next = Btn("التالي", 30, 540, 110, true); next.Click += delegate { Go(page + 1); };
        close = Btn("قفل", 330, 540, 120, false); close.Click += delegate { Close(); };
        Controls.Add(prev); Controls.Add(next); Controls.Add(close);
        anim = new Timer(); anim.Interval = 40; anim.Tick += delegate { tick += 0.025f; if (tick > 1f) tick -= 1f; stage.Invalidate(new Rectangle(0, 130, 780, 250)); };
        anim.Start();
        Go(0);
    }

    protected override void Dispose(bool d) { if (d && anim != null) anim.Dispose(); base.Dispose(d); }

    private Button Btn(string t, int x, int y, int w, bool primary)
    {
        Button b = new Button(); b.Text = t; b.SetBounds(x, y, w, 40); b.FlatStyle = FlatStyle.Flat; b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        b.FlatAppearance.BorderSize = primary ? 0 : 1; b.FlatAppearance.BorderColor = Line;
        b.BackColor = primary ? Blue : Card; b.ForeColor = primary ? Color.FromArgb(4, 18, 31) : Txt; b.Cursor = Cursors.Hand; b.RightToLeft = RightToLeft.Yes;
        return b;
    }

    private void Go(int p)
    {
        page = Math.Max(0, Math.Min(PageCount - 1, p));
        prev.Enabled = page > 0; next.Enabled = page < PageCount - 1;
        saveBtn.Visible = openBtn.Visible = page == 2;
        saved.Visible = page == 2;
        titleLbl.Text = Titles[page]; subLbl.Text = "صفحة " + (page + 1) + " من " + PageCount; bodyLbl.Text = Bodies[page];
        bodyLbl.Bounds = page == 2 ? new Rectangle(30, 262, 720, 120) : (page == 5 ? new Rectangle(30, 232, 720, 250) : new Rectangle(30, 378, 720, 118));
        stage.Invalidate();
    }

    public void ShowPage(int p) { Go(p); }

    private void SaveFile(bool openFolder)
    {
        try
        {
            if (savedPath == null || !File.Exists(savedPath))
            {
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Title = "احفظ license-server.php فين؟"; sfd.Filter = "PHP|*.php"; sfd.FileName = "license-server.php";
                    if (sfd.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllText(sfd.FileName, serverPhp.Replace("\r\n", "\n"), new UTF8Encoding(false));
                    savedPath = sfd.FileName;
                }
            }
            saved.Text = "اتحفظ: " + savedPath + "  (ارفعه على استضافتك)";
            saved.ForeColor = Green;
            if (openFolder) Process.Start("explorer.exe", "/select,\"" + savedPath + "\"");
        }
        catch (Exception ex) { saved.ForeColor = Red; saved.Text = "مقدرتش أحفظ الملف: " + ex.Message; }
    }

    // ---------- drawing ----------
    private static StringFormat RtlFmt(StringAlignment a)
    {
        StringFormat f = new StringFormat(StringFormatFlags.DirectionRightToLeft); f.Alignment = a; f.LineAlignment = StringAlignment.Center; return f;
    }

    private static GraphicsPath Round(Rectangle r, int rad)
    {
        GraphicsPath p = new GraphicsPath(); int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }

    private void Box(Graphics g, Rectangle r, string text, Color edge, string sub)
    {
        using (GraphicsPath p = Round(r, 10)) using (SolidBrush b = new SolidBrush(Card)) using (Pen pen = new Pen(edge, 2f)) { g.FillPath(b, p); g.DrawPath(pen, p); }
        using (Font f = new Font("Segoe UI", 10.5f, FontStyle.Bold)) using (SolidBrush t = new SolidBrush(Txt))
        {
            Rectangle top = new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, sub == null ? r.Height - 8 : r.Height / 2);
            g.DrawString(text, f, t, top, RtlFmt(StringAlignment.Center));
        }
        if (sub != null) using (Font f = new Font("Segoe UI", 8.5f)) using (SolidBrush t = new SolidBrush(Mut))
            g.DrawString(sub, f, t, new Rectangle(r.X + 4, r.Y + r.Height / 2 - 2, r.Width - 8, r.Height / 2 - 4), RtlFmt(StringAlignment.Center));
    }

    private void Arrow(Graphics g, Point a, Point b, Color c)
    {
        using (Pen p = new Pen(c, 3f)) { p.CustomEndCap = new AdjustableArrowCap(5, 6); g.DrawLine(p, a, b); }
    }

    private void Dot(Graphics g, Point a, Point b, float t, Color c)
    {
        float x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t;
        using (SolidBrush br = new SolidBrush(c)) g.FillEllipse(br, x - 8, y - 8, 16, 16);
    }

    private void Cap(Graphics g, string s, Rectangle r, Color c, float size)
    {
        using (Font f = new Font("Segoe UI", size, FontStyle.Bold)) using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, r, RtlFmt(StringAlignment.Center));
    }

    private void PaintStage(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        // diagram area y 100..380
        switch (page)
        {
            case 0:
                for (int i = 0; i < 3; i++) Box(g, new Rectangle(560 - i * 190 + 0, 150, 150, 70), "جهاز " + (i + 1), Blue, "نسخة من البرنامج");
                Cap(g, "؟  كل واحد لوحده ومحدش يعرف باللي حصل", new Rectangle(60, 240, 660, 30), Orange, 11f);
                Box(g, new Rectangle(270, 290, 240, 70), "استضافتك", Green, "ملف license-server.php = الدفتر المشترك");
                break;
            case 1:
                {
                    Rectangle app = new Rectangle(570, 170, 170, 80), srv = new Rectangle(305, 170, 170, 80);
                    Box(g, app, "برنامجك", Blue, "عند العميل"); Box(g, srv, "license-server.php", Orange, "على استضافتك");
                    Point a = new Point(app.X - 4, 195), b = new Point(srv.Right + 8, 195), c = new Point(srv.X - 4, 225), d = new Point(app.X + 0, 225);
                    Arrow(g, a, b, Blue); Cap(g, "1) الجهاز ده مسموح؟", new Rectangle(app.X - 150, 150, 150, 24), Blue, 9f);
                    float t = tick; bool ok = ((int)(DateTime.Now.Ticks / 30000000) % 2) == 0;
                    if (t < 0.5f) Dot(g, a, b, t * 2f, Blue); else Dot(g, c, new Point(srv.X - 160, 225), (t - 0.5f) * 2f, ok ? Green : Red);
                    Box(g, new Rectangle(70, 120, 150, 54), "ok=1  يفتح", Green, null);
                    Box(g, new Rectangle(70, 200, 150, 54), "ok=0  يتقفل", Red, null);
                    Arrow(g, new Point(srv.X - 4, 215), new Point(225, 150), Green); Arrow(g, new Point(srv.X - 4, 235), new Point(225, 230), Red);
                    Cap(g, "2) السيرفر بيرد", new Rectangle(250, 255, 200, 24), Muted(), 9f);
                    Cap(g, "3) البرنامج يتصرف حسب الرد", new Rectangle(60, 290, 660, 30), Txt, 10.5f);
                    break;
                }
            case 2:
                {
                    Box(g, new Rectangle(560, 160, 190, 80), "license-server.php", Orange, "الملف اللي هتحفظه");
                    Box(g, new Rectangle(120, 160, 260, 80), "استضافتك / public_html", Green, "مجلد الموقع");
                    Point a = new Point(555, 200), b = new Point(385, 200);
                    Arrow(g, a, b, Blue); Dot(g, a, b, tick, Blue);
                    Cap(g, "رفع", new Rectangle(420, 165, 130, 24), Blue, 9.5f);
                    break;
                }
            case 3:
                {
                    Rectangle bar = new Rectangle(60, 150, 660, 44);
                    using (GraphicsPath p = Round(bar, 22)) using (SolidBrush b = new SolidBrush(Card)) using (Pen pen = new Pen(Line, 2f)) { g.FillPath(b, p); g.DrawPath(pen, p); }
                    using (Font f = new Font("Consolas", 11f)) using (SolidBrush t = new SolidBrush(Blue))
                        g.DrawString("https://yoursite.com/license-server.php", f, t, new Rectangle(100, 150, 600, 44), new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center });
                    Cap(g, "1) افتحه في المتصفح", new Rectangle(60, 205, 660, 26), Mut, 9.5f);
                    Box(g, new Rectangle(500, 245, 220, 60), "ok=0  reason=bad", Green, "كده شغال تمام");
                    Box(g, new Rectangle(260, 245, 220, 60), "404 أو كود PHP", Red, "الرفع غلط");
                    Box(g, new Rectangle(60, 245, 180, 60), "2) الصقه في شبّاك", Blue, "خانة السيرفر");
                    break;
                }
            case 4:
                {
                    int phase = (int)(tick * 4f); // 0..3 devices appear
                    string[] nm = { "جهاز 1", "جهاز 2", "جهاز 3" };
                    for (int i = 0; i < 3; i++)
                    {
                        bool shown = phase >= i; bool ok = i < 2; Color ec = !shown ? Line : (ok ? Green : Red);
                        Box(g, new Rectangle(560 - i * 190, 150, 150, 80), nm[i], ec, !shown ? "..." : (ok ? "\u2714 اتسجّل" : "\u2716 مرفوض"));
                    }
                    Cap(g, "الحد الأقصى = 2 جهاز", new Rectangle(60, 250, 660, 28), Orange, 11f);
                    Box(g, new Rectangle(240, 295, 300, 60), "licenses.json", Blue, "دفتر البصمات على السيرفر");
                    break;
                }
            default:
                Cap(g, "!", new Rectangle(330, 130, 120, 60), Orange, 30f);
                Cap(g, "ده منع للنسخ العادي، مش قفل مستحيل كسره.", new Rectangle(60, 200, 660, 30), Orange, 11.5f);
                break;
        }
        // dots
        for (int i = 0; i < PageCount; i++)
            using (SolidBrush b = new SolidBrush(i == page ? Blue : Line)) g.FillEllipse(b, 390 + (i - PageCount / 2) * 22 + 6, 502, 10, 10);
    }

    private static Color Muted() { return Mut; }
}
