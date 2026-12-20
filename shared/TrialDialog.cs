// شبّاك — شاشات النسخة التجريبية | Shubbak — trial screens.
//
// Every word a customer sees is passed in from the builder's step 6 (TrialCopy), so nothing
// here is fixed copy: the same code draws what the vendor typed. Used by the generated app
// (src/License.cs) and by the Windows builder's preview buttons, so the preview is the real
// thing.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Shubbak.Design
{
    // What the vendor wrote on step 6 for the trial screens.
    public sealed class TrialCopy
    {
        public string WelcomeTitle = "مرحباً في النسخة التجريبية";
        public string WelcomeText = "";
        public int WelcomeSeconds = 5;
        public string VideoUrl = "";
        public string EndTitle = "انتهت الفترة التجريبية";
        public string EndText = "";
        public string DevName = "";
        public string DevPhone = "";
        public string DeniedText = "هذا البرنامج غير مخصص لهذا الجهاز.";
        public string WhatsApp = "";       // digits only, international, e.g. 201008090753
        public string WhatsAppText = "التجربة بتاعة البرنامج خلصت، وعايز أشترك.";

        public string Who
        {
            get
            {
                string n = (DevName ?? "").Trim(), p = (DevPhone ?? "").Trim();
                if (n.Length == 0 && p.Length == 0) return "";
                if (n.Length == 0) return p;
                if (p.Length == 0) return n;
                return n + "  —  " + p;
            }
        }

    }

    public static class TrialScreen
    {
        static readonly Color Bg = Color.FromArgb(5, 14, 27);
        static readonly Color Field = Color.FromArgb(9, 26, 47);
        static readonly Color Text = Color.FromArgb(242, 247, 255);
        static readonly Color Muted = Color.FromArgb(147, 169, 199);
        static readonly Color Blue = Color.FromArgb(122, 200, 255);
        static readonly Color Accent = Color.FromArgb(41, 163, 255);

        static Form Frame(int w, int h, bool topMost)
        {
            Form f = new Form();
            f.Text = "شبّاك";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterScreen;
            f.MinimizeBox = false; f.MaximizeBox = false;
            f.RightToLeft = RightToLeft.Yes; f.RightToLeftLayout = true;
            f.BackColor = Bg;
            f.ForeColor = Text;
            f.ClientSize = new Size(w, h);
            f.TopMost = topMost;
            return f;
        }

        static Label L(string text, int x, int y, int w, int h, Color color, float size, bool bold)
        {
            return new Label
            {
                Text = text ?? "",
                AutoSize = false,
                Bounds = new Rectangle(x, y, w, h),
                ForeColor = color,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.TopRight
            };
        }

        static Button B(string text, int x, int y, int w, int h)
        {
            return new Button
            {
                Text = string.IsNullOrEmpty(text) ? "تمام" : text,
                Bounds = new Rectangle(x, y, w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.FromArgb(4, 18, 31)
            };
        }

        // First open of a trial (or every open, when the vendor chose that): the welcome card
        // with the demo-video QR. It closes itself after the seconds the vendor set.
        public static void Welcome(TrialCopy c)
        {
            if (c == null) c = new TrialCopy();
            int seconds = c.WelcomeSeconds < 1 ? 5 : (c.WelcomeSeconds > 120 ? 120 : c.WelcomeSeconds);
            string url = (c.VideoUrl ?? "").Trim();
            bool[,] mod = null;
            if (url.Length > 0) { try { mod = QrEnc.Encode(url); } catch { mod = null; } }
            try
            {
                using (Form f = Frame(600, 340, true))
                {
                    f.Controls.Add(L(c.WelcomeTitle, 196, 18, 386, 40, Blue, 13f, true));
                    f.Controls.Add(L(c.WelcomeText, 196, 64, 386, 110, Text, 10f, false));
                    string who = c.Who;
                    f.Controls.Add(L(who.Length > 0 ? "للاشتراك: " + who : "", 196, 182, 386, 24, Blue, 10f, true));
                    Button ok = B("تمام", 245, 288, 110, 34);
                    ok.Click += delegate { f.Close(); };
                    f.Controls.Add(ok);
                    if (mod != null)
                    {
                        QrBox qb = new QrBox();
                        qb.Modules = mod;
                        qb.Bounds = new Rectangle(24, 96, 144, 144);
                        f.Controls.Add(qb);
                        f.Controls.Add(L("امسح الكود وشوف الفيديو", 18, 254, 156, 22, Muted, 8.5f, false));
                    }
                    f.AcceptButton = ok;
                    Timer t = new Timer();
                    t.Interval = seconds * 1000;
                    t.Tick += delegate { try { t.Stop(); f.Close(); } catch { } };
                    f.Shown += delegate { t.Start(); };
                    f.FormClosed += delegate { try { t.Dispose(); } catch { } };
                    f.ShowDialog();
                }
            }
            catch
            {
                try { MessageBox.Show(c.WelcomeText, c.WelcomeTitle, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); } catch { }
            }
        }

        // Wrong machine: the vendor's own message, his name and number, and one button that
        // closes the program for good. Nothing else is shown and nothing opens.
        public static void Denied(TrialCopy c)
        {
            if (c == null) c = new TrialCopy();
            try
            {
                using (Form f = Frame(540, 270, true))
                {
                    f.Controls.Add(L("البرنامج مش هيشتغل على الجهاز ده", 18, 16, 504, 30, Blue, 12f, true));
                    f.Controls.Add(L(c.DeniedText, 18, 54, 504, 100, Text, 10.5f, false));
                    string who = c.Who;
                    f.Controls.Add(L(who.Length > 0 ? "للتواصل: " + who : "", 18, 162, 504, 24, Blue, 10f, true));
                    Button wa = B("تواصل مع المطور", 175, 206, 190, 36);
                    wa.Click += delegate
                    {
                        string url = WhatsAppUrl(c);
                        if (url.Length == 0) return;
                        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                        catch { try { Process.Start(url); } catch { } }
                    };
                    f.Controls.Add(wa);
                    f.AcceptButton = wa;
                    f.ShowDialog();
                }
            }
            catch
            {
                try { MessageBox.Show(c.DeniedText, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); } catch { }
            }
        }

        // The trial is over and the app is locked. The vendor's own words, a button that
        // calls him on WhatsApp, and a backup of the customer's database so his data is not
        // held hostage. backup: null when this build has no database to dump.
        public static void Ended(TrialCopy c, Func<string> backup)
        {
            if (c == null) c = new TrialCopy();
            try
            {
                using (Form f = Frame(560, 350, false))
                {
                    f.Controls.Add(L(c.EndTitle, 18, 16, 524, 32, Blue, 12f, true));
                    f.Controls.Add(L(c.EndText, 18, 54, 524, 92, Text, 10f, false));
                    string who = c.Who;
                    f.Controls.Add(L(who.Length > 0 ? "للتواصل: " + who : "", 18, 150, 524, 24, Blue, 10f, true));

                    Button wa = B("اشترك — كلم المطور", 268, 186, 264, 38);
                    wa.Click += delegate
                    {
                        string url = WhatsAppUrl(c);
                        if (url.Length == 0) return;
                        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                        catch { try { Process.Start(url); } catch { } }
                    };
                    f.Controls.Add(wa);

                    Button ok = B("تمام", 138, 186, 110, 38);
                    ok.Click += delegate { f.Close(); };
                    f.Controls.Add(ok);

                    if (backup != null)
                    {
                        Label hint = L("", 18, 236, 524, 24, Muted, 9f, false);
                        Button bk = B("نسخ احتياطي لقاعدة البيانات", 268, 268, 264, 34);
                        bk.FlatStyle = FlatStyle.Flat;
                        bk.BackColor = Field;
                        bk.ForeColor = Blue;
                        bk.Click += delegate
                        {
                            bk.Enabled = false;
                            bk.Text = "بجهّز الملف...";
                            hint.Text = "";
                            try
                            {
                                string path = backup();
                                bk.Text = "اتحفظ ✓";
                                hint.ForeColor = Color.FromArgb(70, 200, 140);
                                hint.Text = path ?? "";
                            }
                            catch (Exception ex)
                            {
                                bk.Enabled = true;
                                bk.Text = "نسخ احتياطي لقاعدة البيانات";
                                hint.ForeColor = Color.FromArgb(255, 106, 90);
                                hint.Text = ex.Message;
                            }
                        };
                        f.Controls.Add(bk);
                        f.Controls.Add(hint);
                    }

                    f.AcceptButton = wa;
                    f.ShowDialog();
                }
            }
            catch
            {
                try { MessageBox.Show(c.EndText, c.EndTitle, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); } catch { }
            }
        }

        // wa.me link with the vendor's number and the ready-made message.
        static string WhatsAppUrl(TrialCopy c)
        {
            string digits = "";
            foreach (char ch in (c.WhatsApp ?? "")) if (ch >= '0' && ch <= '9') digits += ch;
            if (digits.Length == 0)
            {
                foreach (char ch in (c.DevPhone ?? "")) if (ch >= '0' && ch <= '9') digits += ch;
                if (digits.StartsWith("0")) digits = "20" + digits.Substring(1);
            }
            if (digits.Length == 0) return "";
            string text = (c.WhatsAppText ?? "").Trim();
            return "https://wa.me/" + digits + (text.Length > 0 ? "?text=" + Uri.EscapeDataString(text) : "");
        }

        // Every later open of a trial build: a small strip that says how many days are left.
        public static void Badge(int daysLeft, TrialCopy c)
        {
            if (c == null) c = new TrialCopy();
            try
            {
                Form f = new Form();
                f.FormBorderStyle = FormBorderStyle.None;
                f.StartPosition = FormStartPosition.Manual;
                f.BackColor = Field;
                f.ForeColor = Text;
                f.TopMost = true;
                f.ShowInTaskbar = false;
                f.RightToLeft = RightToLeft.Yes;
                f.RightToLeftLayout = true;
                f.ClientSize = new Size(380, 86);
                try
                {
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    f.Location = new Point(wa.Right - 400, wa.Bottom - 116);
                }
                catch { }
                string line = daysLeft <= 0 ? "آخر يوم في التجربة"
                    : daysLeft == 1 ? "باقي يوم واحد في التجربة"
                    : "باقي " + daysLeft + " يوم في التجربة";
                f.Controls.Add(L(line, 12, 10, 356, 26, Blue, 11f, true));
                string who = c.Who;
                f.Controls.Add(L(who.Length > 0 ? "للاشتراك: " + who : "", 12, 42, 356, 24, Muted, 9f, false));
                Timer tm = new Timer();
                tm.Interval = 6000;
                tm.Tick += delegate { try { tm.Stop(); f.Close(); } catch { } };
                f.Shown += delegate { tm.Start(); };
                f.FormClosed += delegate { try { tm.Dispose(); } catch { } };
                f.Show();
            }
            catch { }
        }

        // Draws a QR matrix: white card, dark modules, a quiet zone of four modules.
        private sealed class QrBox : Control
        {
            public bool[,] Modules;
            public QrBox() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Color.White);
                if (Modules == null) return;
                int n = Modules.GetLength(0);
                int quiet = 4, total = n + quiet * 2;
                float scale = (float)Math.Min(Width, Height) / total;
                float off = (Math.Min(Width, Height) - scale * total) / 2f;
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(6, 18, 32)))
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                            if (Modules[y, x]) e.Graphics.FillRectangle(dark, off + (x + quiet) * scale, off + (y + quiet) * scale, scale, scale);
            }
        }
    }
}
