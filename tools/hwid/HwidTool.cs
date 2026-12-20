// شبّاك — أداة بصمة الجهاز | Shubbak HWID tool.
//
// A small window the customer runs to read the hardware fingerprint of their PC, then
// copies or sends to the developer. No console window at all (built with -target:winexe),
// no network calls, no server: the ID is computed on the machine and only leaves it when
// the customer taps copy/send.
//
//   Shubbak-HWID.exe            -> the ID, with copy / WhatsApp / email buttons
//   Shubbak-HWID.exe --parts    -> also shows the serials it came from
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Shubbak.Hwid;

internal static class HwidToolProgram
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool parts = false;
        foreach (string a in args)
            if (a == "--parts" || a == "/parts" || a == "-p") parts = true;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string[] p = HwidWin.Parts();
        string id = Fingerprint.FromParts(p);
        Application.Run(new HwidForm(id, parts ? p : null));
        return 0;
    }
}

internal sealed class HwidForm : Form
{
    static readonly Color Bg = Color.FromArgb(8, 20, 36);
    static readonly Color Card = Color.FromArgb(14, 34, 60);
    static readonly Color Field = Color.FromArgb(9, 26, 47);
    static readonly Color Border = Color.FromArgb(30, 58, 92);
    static readonly Color TextC = Color.FromArgb(230, 241, 255);
    static readonly Color Muted = Color.FromArgb(143, 169, 196);
    static readonly Color Blue = Color.FromArgb(78, 161, 255);
    static readonly Color Green = Color.FromArgb(70, 200, 140);
    static readonly Color Red = Color.FromArgb(255, 106, 90);

    private readonly string id;
    private readonly TextBox idBox;
    private readonly Label state;
    private readonly Button copyBtn;

    internal HwidForm(string id, string[] parts)
    {
        this.id = id ?? "";
        bool ok = this.id.Length > 0;

        Text = "بصمة الجهاز — شبّاك";
        ClientSize = new Size(470, 320);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        RightToLeft = RightToLeft.Yes;
        Font = new Font("Segoe UI", 9f);

        Label title = new Label();
        title.Text = "بصمة الجهاز";
        title.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
        title.ForeColor = Blue;
        title.AutoSize = true;
        title.Location = new Point(24, 20);
        Controls.Add(title);

        Label sub = new Label();
        sub.Text = ok ? "ابعت الرقم ده للمطوّر عشان يفعّل النسخة على الجهاز ده." : "الأداة دي بتقرا بصمة الجهاز عشان المطوّر يربط النسخة بيه.";
        sub.Font = new Font("Segoe UI", 9.5f);
        sub.ForeColor = Muted;
        sub.AutoSize = false;
        sub.SetBounds(24, 56, 422, 34);
        Controls.Add(sub);

        idBox = new TextBox();
        idBox.ReadOnly = true;
        idBox.TextAlign = HorizontalAlignment.Center;
        idBox.Font = new Font("Consolas", 19f, FontStyle.Bold);
        idBox.BackColor = Field;
        idBox.ForeColor = ok ? TextC : Muted;
        idBox.BorderStyle = BorderStyle.FixedSingle;
        idBox.Text = ok ? this.id : "— — — —";
        idBox.SetBounds(24, 96, 422, 50);
        idBox.Click += delegate { idBox.SelectAll(); };
        idBox.Enter += delegate { idBox.SelectAll(); };
        Controls.Add(idBox);

        state = new Label();
        state.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        state.ForeColor = ok ? Green : Red;
        state.AutoSize = false;
        state.SetBounds(24, 152, 422, 40);
        state.Text = ok
            ? "اضغط «نسخ الرقم» وابعته للمطوّر على واتساب أو إيميل."
            : "مقدرتش أقرا سيريال القرص ولا الماذربورد على الجهاز ده. شغّل الأداة على الجهاز نفسه (مش جوه جهاز وهمي)، ولو لسه بتحصل ابعت الصورة دي للمطوّر.";
        Controls.Add(state);

        copyBtn = MakeButton("نسخ الرقم", 140, true);
        copyBtn.SetBounds(306, 200, 140, 38);
        copyBtn.Enabled = ok;
        copyBtn.Click += delegate { CopyId(); };
        Controls.Add(copyBtn);

        Button wa = MakeButton("إرسال واتساب", 140, false);
        wa.SetBounds(158, 200, 140, 38);
        wa.Enabled = ok;
        wa.Click += delegate { Open("https://wa.me/?text=" + Uri.EscapeDataString(Message())); };
        Controls.Add(wa);

        Button mail = MakeButton("إرسال إيميل", 126, false);
        mail.SetBounds(24, 200, 126, 38);
        mail.Enabled = ok;
        mail.Click += delegate { Open("mailto:?subject=" + Uri.EscapeDataString("بصمة الجهاز") + "&body=" + Uri.EscapeDataString(Message())); };
        Controls.Add(mail);

        Label partsLabel = new Label();
        partsLabel.Font = new Font("Consolas", 8.25f);
        partsLabel.ForeColor = Muted;
        partsLabel.AutoSize = false;
        partsLabel.SetBounds(24, 248, 422, 20);
        if (parts != null && parts.Length >= 2)
            partsLabel.Text = "Board: " + (parts[0].Length > 0 ? parts[0] : "-") + "    Disk: " + (parts[1].Length > 0 ? parts[1] : "-");
        Controls.Add(partsLabel);

        Button close = MakeButton("إغلاق", 90, false);
        close.SetBounds(24, 272, 90, 32);
        close.Click += delegate { Close(); };
        Controls.Add(close);

        Label foot = new Label();
        foot.Text = "أوفلاين بالكامل — الأداة مش بتتصل بأي سيرفر.";
        foot.Font = new Font("Segoe UI", 8.25f);
        foot.ForeColor = Muted;
        foot.AutoSize = true;
        foot.Location = new Point(128, 280);
        Controls.Add(foot);
    }

    private string Message()
    {
        return "بصمة الجهاز: " + id;
    }

    private static Button MakeButton(string text, int width, bool primary)
    {
        Button b = new Button();
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Blue;
        b.FlatAppearance.BorderSize = 1;
        b.BackColor = primary ? Color.FromArgb(20, 70, 120) : Field;
        b.ForeColor = primary ? Color.White : Blue;
        b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
        b.Width = width;
        return b;
    }

    private void CopyId()
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                Clipboard.SetText(id);
                copyBtn.Text = "اتنسخ ✓";
                state.ForeColor = Green;
                state.Text = "اتنسخ. الصقه في واتساب أو إيميل وابعته للمطوّر.";
                Timer t = new Timer();
                t.Interval = 2500;
                t.Tick += delegate { t.Stop(); t.Dispose(); copyBtn.Text = "نسخ الرقم"; };
                t.Start();
                return;
            }
            catch
            {
                System.Threading.Thread.Sleep(120);
            }
        }
        state.ForeColor = Red;
        state.Text = "مقدرتش أنسخ لوحده. علّم على الرقم فوق وانسخه بـCtrl+C.";
        idBox.Focus();
        idBox.SelectAll();
    }

    private void Open(string url)
    {
        try { Process.Start(url); }
        catch (Exception ex)
        {
            state.ForeColor = Red;
            state.Text = "مقدرتش أفتح البرنامج: " + ex.Message + " — انسخ الرقم وابعته بنفسك.";
        }
    }
}
