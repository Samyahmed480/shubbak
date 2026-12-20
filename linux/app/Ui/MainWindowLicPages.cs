using System;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Shubbak.Design;
using Shubbak.Hwid;

namespace Shubbak.Ui
{
    // Steps 6 (subscription) and 7 (server mode). Same fields, same order and the same
    // config keys the Windows build writes, so a project built on Ubuntu behaves exactly
    // like one built on Windows.
    public partial class MainWindow
    {
        // ---- step 6: subscription ----
        readonly CheckBox licEnable = new CheckBox { Content = "فعّل الاشتراك", FontSize = 11 };
        readonly RadioButton licRDays = new RadioButton { Content = "عدد أيام من أول تشغيل", IsChecked = true, FontSize = 11 };
        readonly RadioButton licRDate = new RadioButton { Content = "تاريخ انتهاء", FontSize = 11 };
        readonly RadioButton licRNone = new RadioButton { Content = "من غير مدة", FontSize = 11 };
        readonly TextBox licDaysBox = MakeBox("30");
        readonly TextBox licDateBox = MakeBox("2026-12-31");
        readonly TextBox licHwidBox = MakeBox("ABCD-1234-EFGH-5678");
        readonly ListBox licDevList = new ListBox();
        readonly TextBlock licDevLabel = Txt("أجهزة العميل المسجّلة (Hardware ID) — 0 من 10", 10, MutedBrush, true);
        readonly CheckBox licBind = new CheckBox { Content = "ربط تلقائي بأول جهاز يفتح النسخة (لو القايمة فاضية)", FontSize = 11 };
        const int MaxDevices = 10;
        readonly ComboBox licAfter = new ComboBox { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 260 };
        readonly TextBox licAfterUrl = MakeBox("https://yoursite.com/renew");
        readonly TextBox licAfterMsg = MakeBox("انتهى الاشتراك. تواصل مع المطوّر للتجديد.");
        readonly TextBox licAfterHtml = MakeBox("مسار ملف HTML");
        readonly TextBlock licHint = Txt("", 9, RedBrush);
        string pendingExpiredHtml;

        // ---- step 7: server mode ----
        readonly CheckBox lanCheck = new CheckBox { Content = "تشغيل وضع السيرفر (الشبكة المحلية)", FontSize = 11 };
        readonly TextBox lanPort = MakeBox("8080");
        readonly CheckBox lanAuto = new CheckBox { Content = "اختيار تلقائي لو البورت مشغول", IsChecked = true, FontSize = 11 };
        readonly TextBox lanPass = MakeBox("كلمة سر للأجهزة التانية (اختياري)", true);

        void StyleChecks()
        {
            foreach (CheckBox c in new[] { licEnable, licBind, lanCheck, lanAuto })
            {
                c.Foreground = TextBrush; c.FontFamily = UiFont;
                c.HorizontalAlignment = HorizontalAlignment.Right;
            }
            foreach (RadioButton r in new[] { licRDays, licRDate, licRNone })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "licexp";
                r.HorizontalAlignment = HorizontalAlignment.Right;
            }
        }

        static TextBlock LabelR(string text)
        {
            TextBlock t = Label(text);
            t.HorizontalAlignment = HorizontalAlignment.Right;
            return t;
        }

        Control BuildLicensePage()
        {
            StyleChecks();
            licAfter.ItemsSource = new[] { "رابط موقع", "صفحة HTML (ملف)", "رسالة جاهزة" };
            licAfter.SelectedIndex = 0;
            licAfter.SelectionChanged += (s, e) => SyncLicenseRows();

            licEnable.IsCheckedChanged += (s, e) => SyncLicenseRows();
            licRDays.IsCheckedChanged += (s, e) => SyncLicenseRows();
            licRDate.IsCheckedChanged += (s, e) => SyncLicenseRows();
            licHwidBox.TextChanged += (s, e) =>
            {
                string t = (licHwidBox.Text ?? "").Trim();
                licHwidBox.Foreground = t.Length == 0 || Fingerprint.Valid(t) ? TextBrush : RedBrush;
            };

            licDevList.Height = 92;
            licDevList.HorizontalAlignment = HorizontalAlignment.Stretch;
            licDevList.Background = FieldBrush;
            licDevList.BorderBrush = FieldBorderBrush;
            licDevList.BorderThickness = new Thickness(1);
            licDevList.FontFamily = UiFont;
            licDevList.FontSize = 12;

            Button addBtn = MakeButton("إضافة");
            addBtn.MinWidth = 90;
            Button delBtn = MakeButton("حذف المحدد");
            delBtn.MinWidth = 120;
            Button readBtn = MakeButton("بصمة الجهاز ده");
            readBtn.MinWidth = 150;
            addBtn.Click += (s, e) => AddDevice(licHwidBox.Text, true);
            delBtn.Click += (s, e) =>
            {
                int i = licDevList.SelectedIndex;
                if (i < 0) { licHint.Text = "اختار رقم من القايمة الأول."; return; }
                licDevList.Items.RemoveAt(i);
                UpdateDeviceLabel();
            };
            readBtn.Click += (s, e) =>
            {
                string id = HwidLinux.Id();
                if (id.Length == 0) { licHint.Text = "مقدرتش أقرا سيريال القرص أو الماذربورد على الجهاز ده."; return; }
                AddDevice(id, true);
            };
            StackPanel devButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            devButtons.Children.Add(readBtn); devButtons.Children.Add(addBtn); devButtons.Children.Add(delBtn);
            if ((licDateBox.Text ?? "").Length == 0) licDateBox.Text = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");
            licDaysBox.Width = 100; licDateBox.Width = 130; lanPort.Width = 100; lanPass.Width = 280;
            licDaysBox.HorizontalAlignment = HorizontalAlignment.Right;
            licDateBox.HorizontalAlignment = HorizontalAlignment.Right;
            lanPort.HorizontalAlignment = HorizontalAlignment.Right;
            lanPass.HorizontalAlignment = HorizontalAlignment.Right;

            StackPanel daysRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            daysRow.Children.Add(licDaysBox); daysRow.Children.Add(licRDays);
            StackPanel dateRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            dateRow.Children.Add(licDateBox); dateRow.Children.Add(licRDate);

            StackPanel body = new StackPanel { Spacing = 8 };
            body.Children.Add(Txt("وضع الاشتراك", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(licEnable);
            body.Children.Add(daysRow);
            body.Children.Add(dateRow);
            body.Children.Add(licRNone);
            body.Children.Add(licDevLabel);
            body.Children.Add(licDevList);
            body.Children.Add(licHwidBox);
            body.Children.Add(devButtons);
            body.Children.Add(licBind);
            body.Children.Add(licHint);
            body.Children.Add(Txt("أوفلاين بالكامل: بيتحقق من التاريخ ومن بصمة الجهاز، ومفيش أي اتصال بسيرفر.", 9, HintBrush));
            body.Children.Add(LabelR("بعد انتهاء الاشتراك يفتح"));
            body.Children.Add(licAfter);
            body.Children.Add(licAfterUrl);
            body.Children.Add(licAfterHtml);
            body.Children.Add(licAfterMsg);
            Border card = Card();
            card.Child = body;

            SyncLicenseRows();
            return card;
        }

        void UpdateDeviceLabel()
        {
            licDevLabel.Text = "أجهزة العميل المسجّلة (Hardware ID) — " + licDevList.Items.Count + " من " + MaxDevices;
        }

        // Adds one machine to the licence. complain=true shows the reason when the ID is bad.
        void AddDevice(string raw, bool complain)
        {
            string id = Fingerprint.Format(Fingerprint.Normalize(raw));
            string reason = "";
            if (Fingerprint.Normalize(raw).Length == 0) reason = "اكتب رقم الجهاز أو الصقه الأول، أو دوس «بصمة الجهاز ده».";
            else if (!Fingerprint.Valid(raw)) reason = "الرقم مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو.";
            else if (licDevList.Items.Contains(id)) reason = "الرقم ده مضاف بالفعل.";
            else if (licDevList.Items.Count >= MaxDevices) reason = "الحد الأقصى " + MaxDevices + " أجهزة للاشتراك الواحد.";
            if (reason.Length > 0) { if (complain) licHint.Text = reason; return; }
            licDevList.Items.Add(id);
            licHwidBox.Text = "";
            licHint.Text = "";
            UpdateDeviceLabel();
        }

        System.Collections.Generic.List<string> DeviceIds()
        {
            System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
            foreach (object o in licDevList.Items)
            {
                string n = Fingerprint.Normalize(o as string);
                if (n.Length > 0 && !ids.Contains(n)) ids.Add(n);
            }
            return ids;
        }

        void SyncLicenseRows()
        {
            bool on = licEnable.IsChecked == true;
            licRDays.IsEnabled = licRDate.IsEnabled = licRNone.IsEnabled = on;
            licDaysBox.IsVisible = on && licRDays.IsChecked == true;
            licDateBox.IsVisible = on && licRDate.IsChecked == true;
            licHwidBox.IsEnabled = licBind.IsEnabled = licDevList.IsEnabled = licDevLabel.IsEnabled = on;
            licAfter.IsEnabled = on;
            licAfterUrl.IsVisible = on && licAfter.SelectedIndex == 0;
            licAfterHtml.IsVisible = on && licAfter.SelectedIndex == 1;
            licAfterMsg.IsVisible = on && licAfter.SelectedIndex == 2;
        }

        Control BuildServerPage()
        {
            StyleChecks();
            lanCheck.IsCheckedChanged += (s, e) => SyncServerRows();
            lanPass.MinWidth = 260;

            StackPanel body = new StackPanel { Spacing = 10 };
            body.Children.Add(Txt("وضع السيرفر", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(lanCheck);
            body.Children.Add(NoteBar("باقي الأجهزة على نفس الراوتر تشوف التطبيق من المتصفح، كلهم على نفس بيانات PHP والقاعدة. وقت الفتح البرنامج بيسأل: سيرفر ولا لوحده، والبورت لو مشغول بيتختار لوحده."));
            body.Children.Add(LabelR("البورت"));
            body.Children.Add(lanPort);
            body.Children.Add(lanAuto);
            body.Children.Add(LabelR("كلمة سر للأجهزة التانية (اختياري)"));
            body.Children.Add(lanPass);
            Border card = Card();
            card.Child = body;

            SyncServerRows();
            return card;
        }

        void SyncServerRows()
        {
            bool on = lanCheck.IsChecked == true;
            lanPort.IsEnabled = lanAuto.IsEnabled = lanPass.IsEnabled = on;
        }

        static int Num(string s, int fallback)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), out v) ? v : fallback;
        }

        // Same keys the Windows builder writes into shubbak.cfg.
        string BuildExtraCfg()
        {
            StringBuilder b = new StringBuilder();
            pendingExpiredHtml = null;
            if (licEnable.IsChecked == true)
            {
                b.Append("lic=1\r\n");
                b.Append("licexp=" + (licRDays.IsChecked == true ? "days" : licRDate.IsChecked == true ? "date" : "none") + "\r\n");
                b.Append("licdays=" + Num(licDaysBox.Text, 30) + "\r\n");
                b.Append("licdate=" + (licDateBox.Text ?? "").Trim() + "\r\n");
                // Every licensed machine, comma-separated. The app opens on any of them.
                System.Collections.Generic.List<string> ids = DeviceIds();
                if (ids.Count > 0) b.Append("lichwid=" + string.Join(",", ids.ToArray()) + "\r\n");
                if (licBind.IsChecked == true) b.Append("licbind=1\r\n");
                if (licAfter.SelectedIndex == 0)
                {
                    string t = (licAfterUrl.Text ?? "").Trim();
                    if (t.Length > 0 && !t.StartsWith("http", StringComparison.OrdinalIgnoreCase)) t = "https://" + t;
                    b.Append("afterkind=url\r\nafterurl=" + t + "\r\n");
                }
                else if (licAfter.SelectedIndex == 1 && File.Exists((licAfterHtml.Text ?? "").Trim()))
                {
                    pendingExpiredHtml = licAfterHtml.Text.Trim();
                    b.Append("afterkind=html\r\nafterhtml64=" + Convert.ToBase64String(File.ReadAllBytes(pendingExpiredHtml)) + "\r\n");
                }
                else
                {
                    b.Append("afterkind=msg\r\naftermsg=" + (licAfterMsg.Text ?? "").Replace("\r", " ").Replace("\n", " ").Trim() + "\r\n");
                }
            }
            if (lanCheck.IsChecked == true)
            {
                b.Append("lan=1\r\nlanport=" + Num(lanPort.Text, 8080) + "\r\nlanauto=" + (lanAuto.IsChecked == true ? "1" : "0") + "\r\n");
                string pw = lanPass.Text ?? "";
                if (pw.Length > 0)
                {
                    using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                    {
                        StringBuilder hx = new StringBuilder();
                        foreach (byte hb in sha.ComputeHash(Encoding.UTF8.GetBytes(pw))) hx.Append(hb.ToString("x2"));
                        b.Append("lanhash=" + hx + "\r\n");
                    }
                }
            }
            return b.ToString();
        }

        // Returns "" when the licence step is fine, otherwise the message to show.
        string ValidateLicenseStep()
        {
            if (licEnable.IsChecked != true) return "";
            // An ID typed but not added yet counts: add it, then check the whole list.
            if ((licHwidBox.Text ?? "").Trim().Length > 0) AddDevice(licHwidBox.Text, false);
            if ((licHwidBox.Text ?? "").Trim().Length > 0)
                return "الـHardware ID اللي في الخانة مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو، وبعدين دوس «إضافة».";
            foreach (string id in DeviceIds())
                if (!Fingerprint.Valid(id)) return "في رقم في القايمة مش مظبوط: " + id;
            if (licRDays.IsChecked == true && Num(licDaysBox.Text, -1) < 0)
                return "اكتب عدد أيام صحيح.";
            if (licRDate.IsChecked == true)
            {
                DateTime d;
                if (!DateTime.TryParseExact((licDateBox.Text ?? "").Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d))
                    return "التاريخ لازم يكون بالشكل 2026-12-31.";
            }
            if (licAfter.SelectedIndex == 0 && (licAfterUrl.Text ?? "").Trim().Length == 0)
                return "اكتب الرابط اللي يفتح بعد انتهاء الاشتراك.";
            if (licAfter.SelectedIndex == 1 && !File.Exists((licAfterHtml.Text ?? "").Trim()))
                return "اختار ملف HTML صحيح لصفحة انتهاء الاشتراك.";
            if (licAfter.SelectedIndex == 2 && (licAfterMsg.Text ?? "").Trim().Length == 0)
                return "اكتب رسالة انتهاء الاشتراك.";
            return "";
        }
    }
}
