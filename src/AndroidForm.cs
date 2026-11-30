using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// "Export for Android" window: APK and/or AAB from the same project the user set up in the wizard.
internal sealed class AndroidForm : Form
{
    private readonly AndroidJob job;
    private readonly TextBox nameBox, pkgBox, verBox, codeBox, tplBox, outBox;
    private readonly CheckBox apk, aab, a64, a32, ax86, skipUp;
    private readonly Label status;
    private readonly Button go;
    private readonly TextBox log;
    private bool busy; private string status0;
    private readonly Panel stage = new Panel();

    private TextBox Box(int x, int y, int w, string text, bool ltr)
    {
        TextBox t = new TextBox(); t.SetBounds(x, y, w, 24); t.Text = text; t.BackColor = Theme.Field; t.ForeColor = Theme.Text; t.BorderStyle = BorderStyle.FixedSingle;
        t.RightToLeft = ltr ? RightToLeft.No : RightToLeft.Yes; stage.Controls.Add(t); return t;
    }
    private Label Lbl(string s, int y, bool bold)
    {
        Label l = new Label(); l.Text = s; l.AutoSize = false; l.SetBounds(20, y, 660, 20); l.ForeColor = bold ? Theme.Muted : Theme.Hint; l.Font = Theme.F(bold ? 9f : 8.25f, bold ? FontStyle.Bold : FontStyle.Regular);
        l.RightToLeft = RightToLeft.Yes; l.TextAlign = ContentAlignment.MiddleRight; stage.Controls.Add(l); return l;
    }
    private CheckBox Chk(string s, int x, int y, int w, bool on)
    {
        SkinCheck c = new SkinCheck(); c.Text = s; c.Checked = on; c.ForeColor = Theme.Text; c.RightToLeft = RightToLeft.Yes; c.SetBounds(x, y, w, 22); stage.Controls.Add(c); return c;
    }
    private Button Btn(string s, int x, int y, int w, int h)
    {
        Button b = new Button(); b.Text = s; b.SetBounds(x, y, w, h); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = Theme.Blue; b.ForeColor = Theme.OnBlue;
        b.Font = new Font("Segoe UI", 10f, FontStyle.Bold); b.Cursor = Cursors.Hand; b.RightToLeft = RightToLeft.Yes; b.UseVisualStyleBackColor = false; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 178, 255); b.FlatAppearance.MouseDownBackColor = Color.FromArgb(30, 140, 230); b.ForeColor = Color.FromArgb(4, 18, 31); stage.Controls.Add(b); return b;
    }

    public AndroidForm(AndroidJob j, bool isPhp, string defaultName, string version)
    {
        job = j;
        Text = "شبّاك - تصدير للأندرويد"; StartPosition = FormStartPosition.CenterParent; BackColor = Theme.Bg;
        RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; DoubleBuffered = true; ShowInTaskbar = false; Opacity = 1.0; FormBorderStyle = FormBorderStyle.FixedDialog;
        stage.BackColor = Theme.Bg; stage.RightToLeft = RightToLeft.Yes;
        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(stage, true, null);
        base.Controls.Add(stage);
        int fh = 620; try { fh = Math.Min(620, Screen.FromControl(this).WorkingArea.Height - 60); } catch { }
        if (fh < 420) fh = 420;
        ClientSize = new Size(700, fh); stage.Dock = DockStyle.Fill; stage.AutoScroll = true; stage.AutoScrollMinSize = new Size(680, 620); MaximizeBox = false; MinimizeBox = false; Font = Theme.F(9f, FontStyle.Regular);
        Label t = new Label(); t.Text = "تصدير APK / AAB"; t.Font = Theme.F(16f, FontStyle.Bold); t.ForeColor = Theme.Text; t.SetBounds(20, 12, 660, 32); stage.Controls.Add(t);
        Lbl("APK للتجربة، AAB لـ Google Play. بيشتغل أوفلاين.", 46, false);
        Lbl("اسم التطبيق (تحت الأيقونة)", 76, true); nameBox = Box(20, 98, 660, defaultName, false);
        Lbl("Package ID (تحديث تطبيق موجود = نفس الـ ID ونفس المفتاح)", 130, true); pkgBox = Box(20, 152, 660, AndroidBuilder.SuggestPackage(defaultName), true);
        Lbl("الإصدار / رقم البناء (بيزيد لوحده مع كل بناء)", 184, true);
        verBox = Box(500, 206, 180, version, true); codeBox = Box(400, 206, 90, "1", true);
        apk = Chk("APK", 580, 242, 100, true); aab = Chk("AAB", 470, 242, 100, true);
        if (isPhp)
        {
            Lbl("معالجات الموبايل (ARM64 الأشهر)", 274, true);
            a64 = Chk("arm64-v8a (موبايلات حديثة)", 440, 296, 240, true); a32 = Chk("armeabi-v7a (قديمة 32-bit)", 220, 296, 210, false); ax86 = Chk("x86_64 (محاكي/تابلت)", 40, 296, 170, false);
            skipUp = Chk("استبعد مجلد uploads (ملفات كبيرة للعميل)", 300, 322, 380, false);
        }
        Lbl("مجلد القوالب (اختياري، سيبه فاضي وهيشتغل لوحده)", 352, true); tplBox = Box(20, 374, 560, FindTemplates() ?? "", true);
        
        Button tb = Btn("اختيار", 590, 372, 90, 28); tb.Click += delegate { using (FolderBrowserDialog f = new FolderBrowserDialog()) if (f.ShowDialog() == DialogResult.OK) tplBox.Text = f.SelectedPath; };
        Lbl("مكان حفظ الملفات والمفتاح", 406, true); outBox = Box(20, 428, 560, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Shubbak-Android"), true);
        Button ob = Btn("اختيار", 590, 426, 90, 28); ob.Click += delegate { using (FolderBrowserDialog f = new FolderBrowserDialog()) if (f.ShowDialog() == DialogResult.OK) outBox.Text = f.SelectedPath; };
        go = Btn("إنشاء", 20, 466, 660, 42);
        log = new TextBox(); log.Multiline = true; log.ReadOnly = true; log.ScrollBars = ScrollBars.Vertical; log.SetBounds(20, 516, 660, 58); log.BackColor = Theme.Field; log.ForeColor = Theme.Muted; log.BorderStyle = BorderStyle.FixedSingle; log.RightToLeft = RightToLeft.No; stage.Controls.Add(log);
        status = Lbl("", 580, false); status.SetBounds(20, 580, 660, 36); status.AutoSize = false;
        go.Click += delegate { Start(isPhp); };
        if (status0 != null) { status.ForeColor = Theme.Orange; status.Text = status0; }
    }

    internal static string FindTemplates()
    {
        List<string> roots = new List<string>();
        string b = AppDomain.CurrentDomain.BaseDirectory;
        try { roots.Add(b); roots.Add(Path.GetFullPath(Path.Combine(b, ".."))); } catch { }
        try { roots.Add(Environment.CurrentDirectory); } catch { }
        foreach (Environment.SpecialFolder sf in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments })
            try { roots.Add(Environment.GetFolderPath(sf)); } catch { }
        try { string up = Environment.GetEnvironmentVariable("USERPROFILE"); if (!string.IsNullOrEmpty(up)) roots.Add(Path.Combine(up, "Downloads")); } catch { }
        foreach (string r in roots)
            foreach (string n in new[] { "android-templates", "android templates", "templates", "android", "" })
            {
                try
                {
                    string c = n.Length == 0 ? r : Path.Combine(r, n);
                    if (Directory.Exists(c) && (File.Exists(Path.Combine(c, "link.apk")) || File.Exists(Path.Combine(c, "php.apk.part01")) || File.Exists(Path.Combine(c, "php.apk")))) return c;
                }
                catch { }
            }
        return null;
    }

    private void Log(string s) { if (InvokeRequired) { try { BeginInvoke(new Action<string>(Log), s); } catch { } return; } log.AppendText(s + "\r\n"); }

    private void Start(bool isPhp)
    {
        if (busy) return;
        if (!AndroidBuilder.ValidPackage(pkgBox.Text.Trim())) { status.ForeColor = Theme.Red; status.Text = "الـ Package ID غلط. مثال: com.mycompany.myapp"; return; }
        if (nameBox.Text.Trim().Length == 0) { status.ForeColor = Theme.Red; status.Text = "اكتب اسم التطبيق."; return; }
        if (!apk.Checked && !aab.Checked) { status.ForeColor = Theme.Red; status.Text = "اختار APK أو AAB."; return; }
        int vc; if (!int.TryParse(codeBox.Text.Trim(), out vc) || vc < 1) { status.ForeColor = Theme.Red; status.Text = "رقم البناء لازم رقم صحيح من 1."; return; }
        job.Name = nameBox.Text.Trim(); job.Package = pkgBox.Text.Trim(); job.VersionName = verBox.Text.Trim(); job.VersionCode = vc; job.Apk = apk.Checked; job.Aab = aab.Checked;
        job.TemplateDir = tplBox.Text.Trim(); job.OutDir = outBox.Text.Trim();
        if (isPhp) { job.Abis = new List<string>(); if (a64.Checked) job.Abis.Add("arm64-v8a"); if (a32.Checked) job.Abis.Add("armeabi-v7a"); if (ax86.Checked) job.Abis.Add("x86_64"); if (job.Abis.Count == 0) { status.ForeColor = Theme.Red; status.Text = "اختار معالج واحد على الأقل."; return; } job.SkipUploads = skipUp.Checked; }
        busy = true; go.Enabled = false; status.ForeColor = Theme.Muted; status.Text = job.Kind == "php" ? "جاري الإنشاء... أول مرة بيحمّل قالب PHP (حوالي 70 ميجا لكل نوع) وبعد كده بيشتغل من غير نت." : "جاري الإنشاء...";
        Thread th = new Thread(delegate ()
        {
            string err = null;
            try { AndroidBuilder.Run(job, Log); } catch (Exception ex) { err = ex.Message; }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    busy = false; go.Enabled = true;
                    if (err != null) { status.ForeColor = Theme.Red; status.Text = "حصلت مشكلة: " + err; return; }
                    foreach (string n in job.Notes) Log("تنبيه: " + n);
                    status.ForeColor = Theme.Green; status.Text = "تم! الملفات في: " + job.OutDir + "  (رقم البناء " + job.VersionCode + ")";
                    MessageBox.Show(this, "الملفات اتحفظت في:\n" + job.OutDir + "\n\nلو التثبيت على الموبايل فشل بـ \"تتعارض مع حزمة\": التطبيق القديم بنفس الـ ID متوقّع بمفتاح تاني، امسحه الأول وثبّت من جديد. (التحديث فوق القديم محتاج نفس المفتاح ورقم بناء أكبر، وده بيحصل تلقائي لو بنيته من الشباك ده.)\n\nمهم جدا: خد نسخة احتياطية من ملفات المفتاح (" + Path.GetFileName(job.KeyBase) + ".key و .password.txt و .cer). لو ضاعوا مش هتقدر تحدّث التطبيق على Google Play أبدا. ومتبعتش الباسورد لحد.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                    try { System.Diagnostics.Process.Start("explorer.exe", "\"" + job.OutDir + "\""); } catch { }
                }));
            }
            catch { }
        });
        th.IsBackground = true; th.Start();
    }
}
