// شبّاك — إعدادات النسخ الاحتياطي | Shubbak — automatic backup settings.
//
// The customer picks a folder (with a real folder picker, no typing) and the time of day the
// database is dumped. The vendor can preset both on step 6; when he leaves them empty the
// app asks the customer on the first run. Same window is used to change them later.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Shubbak.Design
{
    public static class BackupDialog
    {
        public static bool Setup(string folder, string time, out string outFolder, out string outTime)
        {
            string chosenFolder = folder ?? "";
            string chosenTime = string.IsNullOrEmpty(time) ? "23:00" : time;
            bool saved = false;
            try
            {
                using (Form f = new Form())
                {
                    f.Text = "النسخ الاحتياطي التلقائي";
                    f.FormBorderStyle = FormBorderStyle.FixedDialog;
                    f.StartPosition = FormStartPosition.CenterScreen;
                    f.MinimizeBox = false; f.MaximizeBox = false;
                    f.RightToLeft = RightToLeft.Yes; f.RightToLeftLayout = true;
                    f.BackColor = Color.FromArgb(5, 14, 27);
                    f.ForeColor = Color.FromArgb(242, 247, 255);
                    f.ClientSize = new Size(560, 250);

                    Label title = new Label
                    {
                        Text = "النسخ الاحتياطي التلقائي",
                        AutoSize = false,
                        Bounds = new Rectangle(18, 16, 524, 28),
                        ForeColor = Color.FromArgb(122, 200, 255),
                        Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                        TextAlign = ContentAlignment.TopRight
                    };
                    Label hint = new Label
                    {
                        Text = "اختار مكان حفظ النسخ والساعة اللي النسخة تتاخد فيها كل يوم. تقدر تغيّرهم في أي وقت من أيقونة البرنامج جنب الساعة.",
                        AutoSize = false,
                        Bounds = new Rectangle(18, 48, 524, 44),
                        ForeColor = Color.FromArgb(147, 169, 199),
                        TextAlign = ContentAlignment.TopRight
                    };
                    Label fl = new Label { Text = "مكان النسخ", AutoSize = false, Bounds = new Rectangle(18, 100, 524, 20), ForeColor = Color.FromArgb(147, 169, 199), TextAlign = ContentAlignment.TopRight };
                    TextBox box = new TextBox
                    {
                        Text = chosenFolder,
                        Bounds = new Rectangle(120, 124, 422, 26),
                        BackColor = Color.FromArgb(9, 26, 47),
                        ForeColor = Color.FromArgb(242, 247, 255),
                        BorderStyle = BorderStyle.FixedSingle,
                        RightToLeft = RightToLeft.No
                    };
                    Button browse = new Button
                    {
                        Text = "تصفح",
                        Bounds = new Rectangle(18, 123, 92, 28),
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(9, 26, 47),
                        ForeColor = Color.FromArgb(122, 200, 255)
                    };
                    browse.Click += delegate
                    {
                        try
                        {
                            using (FolderBrowserDialog d = new FolderBrowserDialog())
                            {
                                d.Description = "اختار مجلد النسخ الاحتياطي";
                                if (box.Text.Trim().Length > 0 && Directory.Exists(box.Text.Trim())) d.SelectedPath = box.Text.Trim();
                                if (d.ShowDialog() == DialogResult.OK) box.Text = d.SelectedPath;
                            }
                        }
                        catch { }
                    };
                    Label tl = new Label { Text = "الساعة", AutoSize = false, Bounds = new Rectangle(18, 160, 524, 20), ForeColor = Color.FromArgb(147, 169, 199), TextAlign = ContentAlignment.TopRight };
                    DateTimePicker pick = new DateTimePicker
                    {
                        Format = DateTimePickerFormat.Custom,
                        CustomFormat = "HH:mm",
                        ShowUpDown = true,
                        Bounds = new Rectangle(400, 184, 142, 26),
                        RightToLeft = RightToLeft.No
                    };
                    try
                    {
                        TimeSpan ts;
                        if (TimeSpan.TryParse(chosenTime, out ts)) pick.Value = DateTime.Today.Add(ts);
                    }
                    catch { }
                    Button ok = new Button
                    {
                        Text = "حفظ",
                        Bounds = new Rectangle(320, 214, 100, 30),
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(41, 163, 255),
                        ForeColor = Color.FromArgb(4, 18, 31)
                    };
                    Button skip = new Button
                    {
                        Text = "بعدين",
                        Bounds = new Rectangle(206, 214, 100, 30),
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(9, 26, 47),
                        ForeColor = Color.FromArgb(147, 169, 199)
                    };
                    ok.Click += delegate
                    {
                        string dir = box.Text.Trim();
                        if (dir.Length == 0) { MessageBox.Show("اختار مكان النسخ الأول (زرار «تصفح»).", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); return; }
                        try { Directory.CreateDirectory(dir); }
                        catch (Exception ex) { MessageBox.Show("مقدرتش أستخدم المكان ده: " + ex.Message, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); return; }
                        chosenFolder = dir;
                        chosenTime = pick.Value.ToString("HH:mm");
                        saved = true;
                        f.Close();
                    };
                    skip.Click += delegate { f.Close(); };

                    f.Controls.Add(title); f.Controls.Add(hint); f.Controls.Add(fl); f.Controls.Add(box); f.Controls.Add(browse);
                    f.Controls.Add(tl); f.Controls.Add(pick); f.Controls.Add(ok); f.Controls.Add(skip);
                    f.AcceptButton = ok;
                    f.ShowDialog();
                }
            }
            catch { }
            outFolder = chosenFolder;
            outTime = chosenTime;
            return saved;
        }
    }
}
