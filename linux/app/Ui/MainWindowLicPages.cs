using System;
using System.Diagnostics;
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
        readonly CheckBox licEnable = new CheckBox { Content = "فعّل حماية النسخة", FontSize = 11 };
        readonly RadioButton licRDays = new RadioButton { Content = "عدد أيام من أول تشغيل", IsChecked = true, FontSize = 11 };
        readonly RadioButton licRDate = new RadioButton { Content = "تاريخ انتهاء", FontSize = 11 };
        readonly RadioButton licRNone = new RadioButton { Content = "من غير مدة", FontSize = 11 };
        readonly TextBox licDaysBox = MakeBox("30");
        readonly TextBox licDateBox = MakeBox("2026-12-31");
        readonly TextBox licHwidBox = MakeBox("");          // read-only: the registered numbers
        // Mode: a subscription bound to machines, or a trial counted from the first open.
        readonly RadioButton licModeSub = new RadioButton { Content = "اشتراك", IsChecked = true, FontSize = 11 };
        readonly RadioButton licModeTrial = new RadioButton { Content = "نسخة تجريبية", FontSize = 11 };
        readonly TextBox trialDaysBox = MakeBox("14");
        readonly TextBox trialDevBox = MakeBox(Copy.DefaultDevName);
        readonly TextBox trialPhoneBox = MakeBox(Copy.DefaultPhone);
        readonly TextBox trialMsgBox = MakeBox(Copy.TrialMessage);
        readonly TextBox trialWelcomeBox = MakeBox(Copy.TrialWelcome);
        readonly TextBox trialWelcomeSecs = MakeBox("5");
        readonly TextBox trialVideoBox = MakeBox("");
        readonly TextBox trialWelcomeTitleBox = MakeBox(Copy.TrialWelcomeTitle);
        readonly TextBox trialEndTitleBox = MakeBox(Copy.TrialEndTitle);
        readonly TextBox bkFolderBox = MakeBox("مجلد النسخ الاحتياطي الافتراضي (فاضي = البرنامج يسأل العميل أول فتح)");
        readonly TextBox bkTimeBox = MakeBox("HH:mm");
        readonly TextBox bkKeepBox = MakeBox("5");
        StackPanel bkBlock;
        readonly TextBox trialWaBox = MakeBox(Copy.WaNumber);
        readonly TextBox trialWaMsgBox = MakeBox(Copy.WaText);
        readonly RadioButton trialWelcomeOnce = new RadioButton { Content = "تظهر أول مرة فقط", IsChecked = true, FontSize = 11 };
        readonly RadioButton trialWelcomeAlways = new RadioButton { Content = "تظهر كل مرة", FontSize = 11 };
        readonly TextBlock trialNote = Txt("النسخة التجريبية مش مربوطة ببصمة جهاز: العد يبدأ أول مرة العميل يفتح النسخة، والتاريخ بيتحفظ في أكتر من مكان.", 9, HintBrush);
        Control trialDaysLabel, trialDevLabel, trialPhoneLabel, trialMsgLabel;
        Control trialWelcomeLabel, trialWelcomeSecsLabel, trialVideoLabel;
        Control trialWelcomeTitleLabel, trialEndTitleLabel;
        Control trialWaLabel, trialWaMsgLabel;
        Control devMsgLabel;
        readonly TextBox devMsgBox = MakeBox(Copy.DeviceMismatch);
        Button deniedPreviewBtn;
        Button trialWelcomePreviewBtn;
        readonly CheckBox licBind = new CheckBox { Content = "ربط تلقائي بأول جهاز يفتح النسخة (لو القايمة فاضية)", FontSize = 11 };
        readonly ComboBox licAfter = new ComboBox { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 260 };
        readonly TextBox licAfterUrl = MakeBox("https://yoursite.com/renew");
        readonly TextBox licAfterMsg = MakeBox("انتهى الاشتراك. تواصل مع المطوّر للتجديد.");
        readonly TextBox licAfterHtml = MakeBox("مسار ملف HTML");
        readonly TextBlock licHint = Txt("", 9, RedBrush);
        string pendingExpiredHtml;

        // ---- step 6, second page: add a device ----
        const int MaxDevices = 10;
        readonly ListBox licDevList = new ListBox();
        readonly TextBox devBox = MakeBox("ABCD-1234-EFGH-5678");
        readonly TextBlock devTitle = Txt("الجهاز رقم 1 من 10", TypeScale.CardTitle, TextBrush, true);
        readonly TextBlock devHint = Txt("الأرقام المسجّلة دلوقتي — تشيل أي واحد بالزر تحتها.", 9, HintBrush);
        Control licCardBody, devCardBody;
        StackPanel trialBlock, subBlock;
        Button trialPreviewBtn;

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
            foreach (RadioButton r in new[] { trialWelcomeOnce, trialWelcomeAlways })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "trialwelcome";
                r.HorizontalAlignment = HorizontalAlignment.Right;
            }
            foreach (RadioButton r in new[] { licModeSub, licModeTrial })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "licmode";
                r.HorizontalAlignment = HorizontalAlignment.Right;
            }
        }

        static TextBlock LabelR(string text)
        {
            TextBlock t = Label(text);
            t.HorizontalAlignment = HorizontalAlignment.Right;
            return t;
        }

        Button MiniButton(string text, int width)
        {
            Button b = MakeButton(text);
            b.MinWidth = width;
            return b;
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

            // Step 6 shows the registered numbers in one field; adding happens on its own page.
            licHwidBox.IsReadOnly = true;
            licHwidBox.FontFamily = UiFont;
            licHwidBox.FontSize = 11;
            licHwidBox.HorizontalAlignment = HorizontalAlignment.Stretch;

            Button addBtn = MiniButton("إضافة جهاز", 130);
            addBtn.Click += (s, e) => ShowDevCard(true);
            Button readBtn = MiniButton("بصمة الجهاز ده", 150);
            readBtn.Click += (s, e) =>
            {
                string id = HwidLinux.Id();
                if (id.Length == 0) { licHint.Text = "مقدرتش أقرا سيريال القرص أو الماذربورد على الجهاز ده."; return; }
                AddDevice(id, true);
            };
            // Hands over the customer-facing tool: it is embedded in this app, so no download.
            Button saveTool = MiniButton("حفظ أداة البصمة", 160);
            saveTool.Click += (s, e) => SaveHwidTool();
            StackPanel devButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            devButtons.Children.Add(readBtn); devButtons.Children.Add(addBtn); devButtons.Children.Add(saveTool);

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

            licModeSub.IsCheckedChanged += (s, e) => SyncLicenseRows();
            licModeTrial.IsCheckedChanged += (s, e) => SyncLicenseRows();
            trialDaysBox.Width = 100; trialDaysBox.HorizontalAlignment = HorizontalAlignment.Right;
            trialDaysBox.Text = "14";
            trialDevBox.Text = Copy.DefaultDevName;
            trialPhoneBox.Text = Copy.DefaultPhone;
            trialMsgBox.Text = Copy.TrialMessage;
            trialWelcomeBox.Text = Copy.TrialWelcome;
            trialWelcomeTitleBox.Text = Copy.TrialWelcomeTitle;
            trialEndTitleBox.Text = Copy.TrialEndTitle;
            trialWaBox.Text = Copy.WaNumber;
            trialWaMsgBox.Text = Copy.WaText;
            trialWaBox.Width = 300; trialWaBox.HorizontalAlignment = HorizontalAlignment.Right;
            trialWaBox.FontFamily = UiFont;
            devMsgBox.Text = Copy.DeviceMismatch;
            devMsgBox.AcceptsReturn = true; devMsgBox.TextWrapping = TextWrapping.Wrap; devMsgBox.Height = 66;
            devMsgBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialWaMsgBox.AcceptsReturn = true; trialWaMsgBox.TextWrapping = TextWrapping.Wrap; trialWaMsgBox.Height = 52;
            trialWaMsgBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialWelcomeSecs.Text = Copy.TrialWelcomeSeconds.ToString();
            trialVideoBox.Text = "";
            trialDevBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialPhoneBox.Width = 300; trialPhoneBox.HorizontalAlignment = HorizontalAlignment.Right;
            trialPhoneBox.FontFamily = UiFont;
            trialMsgBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialMsgBox.AcceptsReturn = true; trialMsgBox.Height = 78;
            trialMsgBox.TextWrapping = TextWrapping.Wrap;
            trialWelcomeBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialWelcomeBox.AcceptsReturn = true; trialWelcomeBox.Height = 66;
            trialWelcomeBox.TextWrapping = TextWrapping.Wrap;
            trialWelcomeSecs.Width = 100; trialWelcomeSecs.HorizontalAlignment = HorizontalAlignment.Right;
            trialVideoBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialNote.TextWrapping = TextWrapping.Wrap;
            foreach (TextBox tb in new[] { trialWelcomeTitleBox, trialEndTitleBox })
            {
                tb.HorizontalAlignment = HorizontalAlignment.Stretch;
                tb.AcceptsReturn = true;
                tb.TextWrapping = TextWrapping.Wrap;
            }
            trialWelcomeTitleBox.Height = 52; trialEndTitleBox.Height = 52;
            trialWelcomeBox.Height = 78; trialMsgBox.Height = 78;

            StackPanel modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, HorizontalAlignment = HorizontalAlignment.Right };
            modeRow.Children.Add(licModeTrial); modeRow.Children.Add(licModeSub);

            Button previewBtn = MiniButton("معاينة الرسالة", 160);
            previewBtn.Click += (s, e) => PreviewTrialScreen();
            trialPreviewBtn = previewBtn;
            StackPanel previewRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            previewRow.Children.Add(previewBtn);

            trialDaysLabel = LabelR("مدة التجربة (أيام)");
            trialDevLabel = LabelR("اسم المطوّر");
            trialPhoneLabel = LabelR("رقم المطوّر");
            trialMsgLabel = LabelR("نص رسالة انتهاء التجربة");
            trialWelcomeTitleLabel = LabelR("عنوان شاشة الترحيب");
            trialWelcomeLabel = LabelR("نص شاشة الترحيب");
            trialWelcomeSecsLabel = LabelR("مدة ظهورها (ثواني)");
            trialVideoLabel = LabelR("لينك فيديو الشرح (يظهر QR في شاشة الترحيب — سيبها فاضية من غير QR)");
            Button welcomeBtn = MiniButton("معاينة شاشة الترحيب", 190);
            welcomeBtn.Click += (s, e) => PreviewTrialWelcome();
            trialWelcomePreviewBtn = welcomeBtn;
            StackPanel welcomePreviewRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            welcomePreviewRow.Children.Add(welcomeBtn);
            trialEndTitleLabel = LabelR("عنوان رسالة انتهاء التجربة");
            devMsgLabel = LabelR("نص رسالة «الجهاز مش مطابق»");
            Button deniedBtn = MiniButton("معاينة رسالة الجهاز", 190);
            deniedBtn.Click += (s, e) => PreviewTrialDenied();
            deniedPreviewBtn = deniedBtn;
            trialWaLabel = LabelR("رقم واتساب المطوّر (بصيغة دولية: 201508090753)");
            trialWaMsgLabel = LabelR("رسالة واتساب الجاهزة");

            StackPanel body = new StackPanel { Spacing = 8 };
            body.Children.Add(Txt("وضع الاشتراك", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(licEnable);
            body.Children.Add(modeRow);
            trialBlock = new StackPanel { Spacing = 8 };
            StackPanel trialDaysRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            trialDaysRow.Children.Add(trialDaysBox); trialDaysRow.Children.Add(trialDaysLabel);
            trialBlock.Children.Add(trialDaysRow);
            StackPanel deniedRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            deniedRow.Children.Add(deniedBtn);
            trialBlock.Children.Add(trialWelcomeTitleLabel);
            trialBlock.Children.Add(trialWelcomeTitleBox);
            trialBlock.Children.Add(trialWelcomeLabel);
            trialBlock.Children.Add(trialWelcomeBox);
            StackPanel welcomeModeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, HorizontalAlignment = HorizontalAlignment.Right };
            welcomeModeRow.Children.Add(trialWelcomeAlways); welcomeModeRow.Children.Add(trialWelcomeOnce);
            trialBlock.Children.Add(LabelR("شاشة الترحيب"));
            trialBlock.Children.Add(welcomeModeRow);
            StackPanel welcomeSecsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            welcomeSecsRow.Children.Add(trialWelcomeSecs); welcomeSecsRow.Children.Add(trialWelcomeSecsLabel);
            trialBlock.Children.Add(welcomeSecsRow);
            trialBlock.Children.Add(trialVideoLabel);
            trialBlock.Children.Add(trialVideoBox);
            trialBlock.Children.Add(trialEndTitleLabel);
            trialBlock.Children.Add(trialEndTitleBox);
            trialBlock.Children.Add(trialMsgLabel);
            trialBlock.Children.Add(trialMsgBox);
            trialBlock.Children.Add(trialWaLabel);
            trialBlock.Children.Add(trialWaBox);
            trialBlock.Children.Add(trialWaMsgLabel);
            trialBlock.Children.Add(trialWaMsgBox);
            trialBlock.Children.Add(previewRow);
            trialBlock.Children.Add(welcomePreviewRow);
            trialBlock.Children.Add(trialNote);
            body.Children.Add(LabelR("اسم المطوّر"));
            body.Children.Add(trialDevBox);
            body.Children.Add(LabelR("رقم المطوّر"));
            body.Children.Add(trialPhoneBox);
            body.Children.Add(devMsgLabel);
            body.Children.Add(devMsgBox);
            body.Children.Add(deniedRow);
            body.Children.Add(trialBlock);
            subBlock = new StackPanel { Spacing = 8 };
            subBlock.Children.Add(daysRow);
            subBlock.Children.Add(dateRow);
            subBlock.Children.Add(licRNone);
            licDevLabelRef = LabelR("أجهزة العميل المسجّلة (Hardware ID) — 0 من 10");
            subBlock.Children.Add(licDevLabelRef);
            subBlock.Children.Add(licHwidBox);
            subBlock.Children.Add(devButtons);
            subBlock.Children.Add(licBind);
            subBlock.Children.Add(licHint);
            subBlock.Children.Add(Txt("أوفلاين بالكامل: بيتحقق من التاريخ ومن بصمة الجهاز، ومفيش أي اتصال بسيرفر.", 9, HintBrush));
            subBlock.Children.Add(LabelR("بعد انتهاء الاشتراك يفتح"));
            subBlock.Children.Add(licAfter);
            subBlock.Children.Add(licAfterUrl);
            subBlock.Children.Add(licAfterHtml);
            subBlock.Children.Add(licAfterMsg);
            body.Children.Add(subBlock);
            bkFolderBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            bkTimeBox.Width = 110; bkTimeBox.HorizontalAlignment = HorizontalAlignment.Right;
            Button bkBrowse = MiniButton("تصفح", 92);
            bkBrowse.Click += async (s2, e2) =>
            {
                try
                {
                    var res = await StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
                    { Title = "مجلد النسخ الاحتياطي الافتراضي", AllowMultiple = false });
                    if (res != null && res.Count > 0) bkFolderBox.Text = res[0].Path.LocalPath;
                }
                catch { }
            };
            StackPanel bkFolderRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
            bkFolderRow.Children.Add(bkFolderBox); bkFolderRow.Children.Add(bkBrowse);
            StackPanel bkTimeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            bkTimeRow.Children.Add(bkTimeBox); bkTimeRow.Children.Add(LabelR("ساعة النسخة اليومية (HH:mm)"));
            bkKeepBox.Text = "5"; bkKeepBox.Width = 100; bkKeepBox.HorizontalAlignment = HorizontalAlignment.Right;
            StackPanel bkKeepRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            bkKeepRow.Children.Add(bkKeepBox); bkKeepRow.Children.Add(LabelR("عدد النسخ المحفوظة (1 = نسخة واحدة بتتبدل كل يوم)"));
            bkBlock = new StackPanel { Spacing = 8 };
            bkBlock.Children.Add(LabelR("مجلد النسخ الاحتياطي الافتراضي (سيبه فاضي = البرنامج يسأل العميل أول فتح)"));
            bkBlock.Children.Add(bkFolderRow);
            bkBlock.Children.Add(bkTimeRow);
            bkBlock.Children.Add(bkKeepRow);
            body.Children.Add(bkBlock);
            Border card = Card();
            card.Child = body;
            licCardBody = card;

            devCardBody = BuildDevCard();
            devCardBody.IsVisible = false;

            StackPanel host = new StackPanel { Spacing = 0 };
            host.Children.Add(licCardBody);
            host.Children.Add(devCardBody);

            SyncLicenseRows();
            return host;
        }

        Control BuildDevCard()
        {
            devBox.TextChanged += (s, e) =>
            {
                string t = (devBox.Text ?? "").Trim();
                devBox.Foreground = t.Length == 0 || Fingerprint.Valid(t) ? TextBrush : RedBrush;
            };

            Button devAdd = MiniButton("إضافة الجهاز", 130);
            devAdd.Click += (s, e) => AddDevice(devBox.Text, true);
            Button devRead = MiniButton("بصمة الجهاز ده", 150);
            devRead.Click += (s, e) =>
            {
                string id = HwidLinux.Id();
                if (id.Length == 0) { devHint.Text = "مقدرتش أقرا سيريال القرص أو الماذربورد على الجهاز ده."; return; }
                AddDevice(id, true);
            };
            Button back = MiniButton("رجوع للاشتراك", 130);
            back.Click += (s, e) => ShowDevCard(false);
            Button del = MiniButton("حذف المحدد", 120);
            del.Click += (s, e) =>
            {
                int i = licDevList.SelectedIndex;
                if (i < 0) { devHint.Text = "اختار رقم من القايمة الأول."; return; }
                licDevList.Items.RemoveAt(i);
                UpdateDeviceLabel();
            };

            licDevList.Height = 96;
            licDevList.HorizontalAlignment = HorizontalAlignment.Stretch;
            licDevList.Background = FieldBrush;
            licDevList.BorderBrush = FieldBorderBrush;
            licDevList.BorderThickness = new Thickness(1);
            licDevList.FontFamily = UiFont;
            licDevList.FontSize = 12;

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(devRead); buttons.Children.Add(devAdd); buttons.Children.Add(back);

            StackPanel body = new StackPanel { Spacing = 8 };
            body.Children.Add(Txt("إضافة جهاز للاشتراك", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(devTitle);
            body.Children.Add(devBox);
            body.Children.Add(buttons);
            body.Children.Add(licDevList);
            StackPanel delRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            delRow.Children.Add(del);
            body.Children.Add(delRow);
            body.Children.Add(devHint);
            Border card = Card();
            card.Child = body;
            return card;
        }

        void SaveHwidTool()
        {
            try
            {
                // On Linux the tool is part of Shubbak itself (shubbak --hwid-gui), so the
                // button writes a launcher the vendor can send with the .deb.
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
                if (!Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string path = Path.Combine(dir, "Shubbak-HWID.sh");
                string script = "#!/bin/sh\n# شبّاك — أداة بصمة الجهاز (لينكس)\n# بيفتح نافذة البصمة. محتاج شبّاك مثبّت (deb).\nexec shubbak --hwid-gui \"$@\"\n";
                File.WriteAllText(path, script);
                try { Process.Start("chmod", "+x \"" + path + "\""); } catch { }
                ShowInfo("أداة البصمة", "اتحفظت هنا:\n" + path + "\n\nعلى لينكس الأداة جوه شبّاك نفسه: العميل يشغّل «shubbak-hwid» أو الملف ده، وهتفتح نافذة البصمة. ابعته مع ملف الـdeb.");
            }
            catch (Exception ex) { ShowInfo("أداة البصمة", "مقدرتش أحفظ الأداة: " + ex.Message); }
        }

        void ShowInfo(string title, string text)
        {
            Window w = new Window
            {
                Title = title,
                Width = 540,
                Height = 250,
                Background = Br(Palette.Bg),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = UiFont
            };
            StackPanel body = new StackPanel { Spacing = 12, Margin = new Thickness(22) };
            TextBlock t = Txt(text, 11, TextBrush);
            t.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(t);
            Button ok = MakeButton("تمام");
            ok.HorizontalAlignment = HorizontalAlignment.Left;
            ok.Click += (s, e) => w.Close();
            body.Children.Add(ok);
            w.Content = body;
            w.ShowDialog(this);
        }

        void ShowDevCard(bool on)
        {
            if (licCardBody == null || devCardBody == null) return;
            licCardBody.IsVisible = !on;
            devCardBody.IsVisible = on;
            if (on)
            {
                devBox.Text = "";
                UpdateDeviceLabel();
                devBox.Focus();
            }
        }

        void UpdateDeviceLabel()
        {
            int n = licDevList.Items.Count;
            if (licDevLabelRef != null) licDevLabelRef.Text = "أجهزة العميل المسجّلة (Hardware ID) — " + n + " من " + MaxDevices;
            StringBuilder all = new StringBuilder();
            foreach (object o in licDevList.Items) { if (all.Length > 0) all.Append(", "); all.Append(o); }
            licHwidBox.Text = all.ToString();
            devTitle.Text = "الجهاز رقم " + Math.Min(n + 1, MaxDevices) + " من " + MaxDevices;
        }

        TextBlock licDevLabelRef;

        // Adds one machine to the licence. complain=true shows the reason when the ID is bad.
        void AddDevice(string raw, bool complain)
        {
            string id = Fingerprint.Format(Fingerprint.Normalize(raw));
            string reason = "";
            if (Fingerprint.Normalize(raw).Length == 0) reason = "اكتب رقم الجهاز أو الصقه الأول، أو دوس «بصمة الجهاز ده».";
            else if (!Fingerprint.Valid(raw)) reason = "الرقم مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو.";
            else if (licDevList.Items.Contains(id)) reason = "الرقم ده مضاف بالفعل.";
            else if (licDevList.Items.Count >= MaxDevices) reason = "الحد الأقصى " + MaxDevices + " أجهزة للاشتراك الواحد.";
            if (reason.Length > 0)
            {
                if (complain) { devHint.Text = reason; licHint.Text = reason; }
                return;
            }
            licDevList.Items.Add(id);
            devBox.Text = "";
            devHint.Text = "تمت الإضافة. تقدر تضيف جهاز تاني من نفس الصفحة، أو ترجع للاشتراك.";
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
            bool trial = licModeTrial.IsChecked == true;
            licModeSub.IsVisible = licModeTrial.IsVisible = on;
            if (trialBlock != null) trialBlock.IsVisible = on && trial;
            if (bkBlock != null) bkBlock.IsVisible = on;
            if (subBlock != null) subBlock.IsVisible = on && !trial;
            licRDays.IsEnabled = licRDate.IsEnabled = licRNone.IsEnabled = on;
            licDaysBox.IsVisible = on && licRDays.IsChecked == true;
            licDateBox.IsVisible = on && licRDate.IsChecked == true;
            licHwidBox.IsEnabled = licBind.IsEnabled = on;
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

        // The developer's name, number and the "wrong machine" message: used by the trial
        // screens and by the device check in a subscription build.
        string WhoLines()
        {
            StringBuilder b = new StringBuilder();
            b.Append("trialdev=" + CfgLine(trialDevBox.Text) + "\r\n");
            b.Append("trialphone=" + CfgLine(trialPhoneBox.Text) + "\r\n");
            b.Append("devicemsg=" + CfgLine(devMsgBox.Text) + "\r\n");
            return b.ToString();
        }

        // The optional backup presets, empty when the vendor leaves them blank.
        string BackupLines()
        {
            StringBuilder b = new StringBuilder();
            string dir = CfgLine(bkFolderBox.Text);
            string t = CfgLine(bkTimeBox.Text);
            if (dir.Length > 0) b.Append("bkfolder=" + dir + "\r\n");
            if (t.Length > 0) b.Append("bktime=" + t + "\r\n");
            b.Append("bkkeep=" + Math.Max(1, Math.Min(50, Num(bkKeepBox.Text, 5))) + "\r\n");
            return b.ToString();
        }

        static string CfgLine(string text)
        {
            return (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        // The QR matrix as a bitmap, drawn with the same encoder the Windows build uses.
        static Avalonia.Media.Imaging.WriteableBitmap QrImage(string url)
        {
            bool[,] m = QrEnc.Encode(url);
            int n = m.GetLength(0), quiet = 4, total = n + quiet * 2, scale = 6, px = total * scale;
            Avalonia.Media.Imaging.WriteableBitmap bmp = new Avalonia.Media.Imaging.WriteableBitmap(
                new PixelSize(px, px), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
            using (Avalonia.Platform.ILockedFramebuffer fb = bmp.Lock())
            {
                int stride = fb.RowBytes;
                byte[] buf = new byte[stride * px];
                for (int i = 0; i < buf.Length; i += 4) { buf[i] = 255; buf[i + 1] = 255; buf[i + 2] = 255; buf[i + 3] = 255; }
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        if (m[y, x])
                        {
                            int x0 = (x + quiet) * scale, y0 = (y + quiet) * scale;
                            for (int dy = 0; dy < scale; dy++)
                                for (int dx = 0; dx < scale; dx++)
                                {
                                    int o = (y0 + dy) * stride + (x0 + dx) * 4;
                                    buf[o] = 32; buf[o + 1] = 18; buf[o + 2] = 6; buf[o + 3] = 255;
                                }
                        }
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, fb.Address, buf.Length);
            }
            return bmp;
        }

        // The first-open welcome card, QR included, exactly as the customer sees it.
        void PreviewTrialWelcome()
        {
            string url = CfgLine(trialVideoBox.Text);
            Avalonia.Media.Imaging.WriteableBitmap qr = null;
            if (url.Length > 0) { try { qr = QrImage(url); } catch { qr = null; } }

            Window w = new Window
            {
                Title = "شبّاك",
                Width = 600,
                Height = 360,
                Background = Br(Palette.Bg),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = UiFont
            };
            Grid grid = new Grid { Margin = new Thickness(20) };
            grid.ColumnDefinitions.Add(new ColumnDefinition(170, GridUnitType.Pixel));
            grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            StackPanel right = new StackPanel { Spacing = 10 };
            right.Children.Add(Txt(CfgLine(trialWelcomeTitleBox.Text), 16, Br(Palette.Blue), true));
            TextBlock m = Txt(CfgLine(trialWelcomeBox.Text), 11, TextBrush);
            m.TextWrapping = TextWrapping.Wrap;
            right.Children.Add(m);
            string dev = CfgLine(trialDevBox.Text);
            string ph = CfgLine(trialPhoneBox.Text);
            right.Children.Add(Txt("للاشتراك: " + (dev.Length > 0 ? dev : "المطوّر") + (ph.Length > 0 ? "  —  " + ph : ""), 11, Br(Palette.Blue), true));
            Button ok = MakeButton("تمام");
            ok.HorizontalAlignment = HorizontalAlignment.Center;
            ok.Click += (s, e) => w.Close();
            right.Children.Add(ok);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
            if (qr != null)
            {
                StackPanel left = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                left.Children.Add(new Image { Source = qr, Width = 144, Height = 144 });
                TextBlock cap = Txt("امسح الكود وشوف الفيديو", 9, HintBrush);
                cap.HorizontalAlignment = HorizontalAlignment.Center;
                left.Children.Add(cap);
                Grid.SetColumn(left, 0);
                grid.Children.Add(left);
            }
            w.Content = grid;
            w.ShowDialog(this);
        }

        // The wrong-machine screen: the vendor's message, his name and number, «فاهمين».
        void PreviewTrialDenied()
        {
            string dev = CfgLine(trialDevBox.Text);
            string ph = CfgLine(trialPhoneBox.Text);
            Window w = new Window
            {
                Title = "شبّاك",
                Width = 540,
                Height = 300,
                Background = Br(Palette.Bg),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = UiFont
            };
            StackPanel body = new StackPanel { Spacing = 10, Margin = new Thickness(22) };
            body.Children.Add(Txt("البرنامج مش هيشتغل على الجهاز ده", 16, Br(Palette.Blue), true));
            TextBlock m = Txt(CfgLine(devMsgBox.Text), 12, TextBrush);
            m.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(m);
            string who = dev + (ph.Length > 0 ? "  —  " + ph : "");
            if (who.Trim().Length > 0) body.Children.Add(Txt("للتواصل: " + who, 11, Br(Palette.Blue), true));
            Button wa = MakeButton("تواصل مع المطور");
            wa.HorizontalAlignment = HorizontalAlignment.Center;
            wa.Click += (s, e) =>
            {
                string digits = "";
                foreach (char ch in CfgLine(trialWaBox.Text)) if (ch >= '0' && ch <= '9') digits += ch;
                if (digits.Length == 0) return;
                string text = CfgLine(trialWaMsgBox.Text);
                string url = "https://wa.me/" + digits + (text.Length > 0 ? "?text=" + Uri.EscapeDataString(text) : "");
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            };
            body.Children.Add(wa);
            w.Content = body;
            w.ShowDialog(this);
        }

        // The exact screen the customer's app shows when the trial runs out.
        void PreviewTrialScreen()
        {
            Window w = new Window
            {
                Title = "شبّاك",
                Width = 520,
                Height = 300,
                Background = Br(Palette.Bg),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = UiFont
            };
            StackPanel body = new StackPanel { Spacing = 10, Margin = new Thickness(22) };
            body.Children.Add(Txt(CfgLine(trialEndTitleBox.Text), 16, Br(Palette.Blue), true));
            TextBlock m = Txt(CfgLine(trialMsgBox.Text), 11, TextBrush);
            m.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(m);
            string dev = CfgLine(trialDevBox.Text);
            string ph = CfgLine(trialPhoneBox.Text);
            body.Children.Add(Txt("للتواصل: " + (dev.Length > 0 ? dev : "المطوّر") + (ph.Length > 0 ? "  —  " + ph : ""), 11, Br(Palette.Blue), true));
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            Button ok = MakeButton("تمام");
            ok.Click += (s, e) => w.Close();
            Button wa = MakeButton("اشترك — كلم المطور");
            wa.Click += (s, e) =>
            {
                string digits = "";
                foreach (char ch in CfgLine(trialWaBox.Text)) if (ch >= '0' && ch <= '9') digits += ch;
                if (digits.Length == 0) return;
                string text = CfgLine(trialWaMsgBox.Text);
                string url = "https://wa.me/" + digits + (text.Length > 0 ? "?text=" + Uri.EscapeDataString(text) : "");
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            };
            buttons.Children.Add(ok); buttons.Children.Add(wa);
            body.Children.Add(buttons);
            StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            Button bk = MakeButton("نسخ احتياطي لقاعدة البيانات");
            bk.IsEnabled = false;
            tools.Children.Add(bk);
            body.Children.Add(tools);
            body.Children.Add(Txt("زرار النسخ الاحتياطي شغال في نسخة العميل (بيعمل ملف واحد لقاعدة البيانات).", 9, HintBrush));
            w.Content = body;
            w.ShowDialog(this);
        }

        // Same keys the Windows builder writes into shubbak.cfg.
        string BuildExtraCfg()
        {
            StringBuilder b = new StringBuilder();
            pendingExpiredHtml = null;
            if (licEnable.IsChecked == true)
            {
                b.Append("lic=1\r\n");
                if (licModeTrial.IsChecked == true)
                {
                    // Trial build: no machine binding. Text, developer name and number are
                    // the vendor's, written from step 6 — nothing here is fixed in code.
                    b.Append("licexp=none\r\n");
                    b.Append("trial=1\r\n");
                    b.Append("trialdays=" + Math.Max(1, Num(trialDaysBox.Text, 14)) + "\r\n");
                    b.Append(WhoLines());
                    b.Append("trialwelcometitle=" + CfgLine(trialWelcomeTitleBox.Text) + "\r\n");
                    b.Append("trialwelcome=" + CfgLine(trialWelcomeBox.Text) + "\r\n");
                    b.Append("trialwelcomesecs=" + Math.Max(1, Num(trialWelcomeSecs.Text, 5)) + "\r\n");
                    b.Append("trialwelcomemode=" + (trialWelcomeAlways.IsChecked == true ? "always" : "once") + "\r\n");
                    string vid = CfgLine(trialVideoBox.Text);
                    if (vid.Length > 0) b.Append("trialvideo=" + vid + "\r\n");
                    b.Append("trialendtitle=" + CfgLine(trialEndTitleBox.Text) + "\r\n");
                    b.Append("trialmsg=" + CfgLine(trialMsgBox.Text) + "\r\n");
                    b.Append("trialwa=" + CfgLine(trialWaBox.Text) + "\r\n");
                    b.Append("trialwamsg=" + CfgLine(trialWaMsgBox.Text) + "\r\n");
                    b.Append(BackupLines());
                    goto lan;
                }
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
                    b.Append(BackupLines());
                }
            }
            lan:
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
            if (licModeTrial.IsChecked == true)
            {
                if (Num(trialDaysBox.Text, 0) < 1) return "اكتب مدة التجربة بالأيام (يوم واحد على الأقل).";
                if ((trialDevBox.Text ?? "").Trim().Length == 0) return "اكتب اسم المطوّر اللي هيظهر في رسالة انتهاء التجربة.";
                if ((trialPhoneBox.Text ?? "").Trim().Length == 0) return "اكتب رقم المطوّر اللي هيظهر في رسالة انتهاء التجربة.";
                if ((trialMsgBox.Text ?? "").Trim().Length == 0) return "اكتب نص رسالة انتهاء التجربة.";
                if ((trialWelcomeBox.Text ?? "").Trim().Length == 0) return "اكتب نص شاشة الترحيب اللي تظهر أول فتحة.";
                if (Num(trialWelcomeSecs.Text, 0) < 1) return "مدة ظهور شاشة الترحيب لازم ثانية واحدة على الأقل.";
                string vu = (trialVideoBox.Text ?? "").Trim();
                if (vu.Length > 0 && !vu.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return "لينك الفيديو لازم يبدأ بـ http أو https.";
                return "";
            }
            // A number typed on the add page but not added yet counts: add it first.
            if ((devBox.Text ?? "").Trim().Length > 0) AddDevice(devBox.Text, false);
            if ((devBox.Text ?? "").Trim().Length > 0)
                return "الـHardware ID اللي في الخانة مش مظبوط: 16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ. شغّل Shubbak-HWID.exe --copy والصق الرقم زي ما هو، وبعدين دوس «إضافة الجهاز».";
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
