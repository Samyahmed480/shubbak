using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Controls.Presenters;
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
        WrapPanel devChips;             // the registered numbers, one chip each
        TextBlock devChipsEmpty;        // the "nothing registered yet" line
        TextBlock devCountText;         // the "n من 10" pill on the device section
        TextBlock devPosText;           // the same pill on the add-device page
        TextBlock devListEmpty;         // the empty state of the registered-numbers list
        Border devListEmptyFrame;       // the frame around that empty state
        Button devDelBtn;               // "حذف المحدد": only meaningful once a number is in the list
        StackPanel devSection;          // the developer's name / number / message block
        Control licOffNote;             // shown while the protection switch is off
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
                // Arabic reads right to left, so the box itself belongs on the right of
                // its label, not on the left where the default template puts it.
                c.FlowDirection = FlowDirection.RightToLeft;
            }
            foreach (RadioButton r in new[] { licRDays, licRDate, licRNone })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "licexp";
                r.HorizontalAlignment = HorizontalAlignment.Right;
                r.FlowDirection = FlowDirection.RightToLeft;
            }
            foreach (RadioButton r in new[] { trialWelcomeOnce, trialWelcomeAlways })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "trialwelcome";
                r.HorizontalAlignment = HorizontalAlignment.Right;
                r.FlowDirection = FlowDirection.RightToLeft;
            }
            foreach (RadioButton r in new[] { licModeSub, licModeTrial })
            {
                r.Foreground = TextBrush; r.FontFamily = UiFont; r.GroupName = "licmode";
                r.HorizontalAlignment = HorizontalAlignment.Right;
                r.FlowDirection = FlowDirection.RightToLeft;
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

        // ---------- licence page: layout helpers ----------
        // The page used to be one flat column of controls, so every field looked like part
        // of the one above it. These give it sections, a right-aligned label column and a
        // single place that decides spacing.

        static Control Divider()
        {
            return new Border
            {
                Height = 1,
                Background = Br(Palette.CardBorder),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 2, 0, 2)
            };
        }

        static Control SectionHead(string title, Control aside = null)
        {
            Border bar = new Border
            {
                Width = 3,
                Height = 13,
                CornerRadius = new CornerRadius(2),
                Background = BlueBrush,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock t = Txt(title, 11.5f, TextBrush, true);
            t.VerticalAlignment = VerticalAlignment.Center;

            DockPanel row = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(bar, Dock.Right);
            row.Children.Add(bar);
            if (aside != null)
            {
                aside.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(aside, Dock.Left);
                row.Children.Add(aside);
            }
            row.Children.Add(t);
            return row;
        }

        // A label with its field under it: every full-width field on the page uses this.
        static Control Field(string label, Control box)
        {
            StackPanel s = new StackPanel { Spacing = 6 };
            s.Children.Add(Label(label));
            s.Children.Add(box);
            return s;
        }

        // Two fields side by side. The first one sits on the right, as it is read first.
        static Control TwoCol(Control right, Control left)
        {
            Grid g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
            Grid.SetColumn(right, 2);
            Grid.SetColumn(left, 0);
            g.Children.Add(right);
            g.Children.Add(left);
            return g;
        }

        // One line: the label (or radio) on the right, a short field to its left.
        static Control Pair(Control right, Control left, double leftWidth)
        {
            Grid g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            right.VerticalAlignment = VerticalAlignment.Center;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(right, 2);
            g.Children.Add(right);
            if (left != null)
            {
                left.VerticalAlignment = VerticalAlignment.Center;
                if (leftWidth > 0) left.Width = leftWidth;
                left.Margin = new Thickness(12, 0, 0, 0);
                Grid.SetColumn(left, 1);
                g.Children.Add(left);
            }
            return g;
        }

        Button PrimaryButton(string text, int width)
        {
            Button b = MakeButton(text);
            b.MinWidth = width;
            b.Background = BlueBrush;
            b.BorderBrush = BlueBrush;
            b.BorderThickness = new Thickness(0);
            b.Content = Txt(text, TypeScale.SecondaryButton, OnBlueBrush, true);
            // The Fluent theme paints the inner presenter grey on hover, which would turn
            // the one blue action on the page into a grey one the moment the mouse
            // crosses it. Keep the blue in every state.
            b.Styles.Add(new Style(x => x.OfType<ContentPresenter>())
            {
                Setters =
                {
                    new Setter(ContentPresenter.BackgroundProperty, BlueBrush)
                }
            });
            return b;
        }

        static Control IdChip(string id)
        {
            return new Border
            {
                Background = FieldBrush,
                BorderBrush = FieldBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Child = new TextBlock
                {
                    Text = id,
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = TextBrush
                }
            };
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
            licModeSub.IsCheckedChanged += (s, e) => SyncLicenseRows();
            licModeTrial.IsCheckedChanged += (s, e) => SyncLicenseRows();

            if ((licDateBox.Text ?? "").Length == 0) licDateBox.Text = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");
            licDaysBox.Width = 90; licDateBox.Width = 130; lanPort.Width = 100; lanPass.Width = 280;
            licEnable.Content = Txt("فعّل حماية النسخة", 12.5f, TextBrush, true);

            // The three device actions. Reading this machine is the one people reach for,
            // so it is the blue one; adding a number and exporting the tool are quieter.
            Button addBtn = MiniButton("إضافة جهاز", 120);
            addBtn.Click += (s, e) => ShowDevCard(true);
            Button readBtn = PrimaryButton("بصمة الجهاز ده", 150);
            readBtn.Click += (s, e) =>
            {
                string id = HwidLinux.Id();
                if (id.Length == 0) { licHint.Text = "مقدرتش أقرا سيريال القرص أو الماذربورد على الجهاز ده."; return; }
                AddDevice(id, true);
            };
            Button saveTool = MiniButton("حفظ أداة البصمة", 150);
            saveTool.Click += (s, e) => SaveHwidTool();
            StackPanel devButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                FlowDirection = FlowDirection.RightToLeft
            };
            devButtons.Children.Add(readBtn); devButtons.Children.Add(addBtn); devButtons.Children.Add(saveTool);

            // ---- field settings: same fields, same values, same keys as before ----
            trialDaysBox.Width = 90;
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
            trialWaMsgBox.AcceptsReturn = true; trialWaMsgBox.TextWrapping = TextWrapping.Wrap; trialWaMsgBox.Height = 52;
            trialWelcomeSecs.Text = Copy.TrialWelcomeSeconds.ToString();
            trialVideoBox.Text = "";
            trialPhoneBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            trialPhoneBox.FontFamily = UiFont;
            trialMsgBox.AcceptsReturn = true; trialMsgBox.Height = 78; trialMsgBox.TextWrapping = TextWrapping.Wrap;
            trialWelcomeBox.AcceptsReturn = true; trialWelcomeBox.Height = 66; trialWelcomeBox.TextWrapping = TextWrapping.Wrap;
            trialWelcomeSecs.Width = 90;
            trialNote.TextWrapping = TextWrapping.Wrap;
            trialWelcomeTitleBox.Height = 52; trialEndTitleBox.Height = 52;
            trialWelcomeBox.Height = 78; trialMsgBox.Height = 78;
            foreach (TextBox tb in new[] { trialWelcomeTitleBox, trialEndTitleBox })
            {
                tb.AcceptsReturn = true;
                tb.TextWrapping = TextWrapping.Wrap;
            }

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
            StackPanel deniedRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            deniedRow.Children.Add(deniedBtn);
            trialWaLabel = LabelR("رقم واتساب المطوّر (بصيغة دولية: 201508090753)");
            trialWaMsgLabel = LabelR("رسالة واتساب الجاهزة");

            // ---------- section 1: the switch ----------
            StackPanel secSwitch = new StackPanel { Spacing = 12 };
            secSwitch.Children.Add(SectionHead("وضع الاشتراك"));
            secSwitch.Children.Add(licEnable);
            StackPanel modeRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 22,
                HorizontalAlignment = HorizontalAlignment.Right,
                FlowDirection = FlowDirection.RightToLeft
            };
            modeRow.Children.Add(licModeSub); modeRow.Children.Add(licModeTrial);
            secSwitch.Children.Add(modeRow);

            // ---------- section 2: the developer's details (used by both modes) ----------
            devSection = new StackPanel { Spacing = 12 };
            devSection.Children.Add(Divider());
            devSection.Children.Add(SectionHead("بيانات المطوّر"));
            StackPanel devNameField = new StackPanel { Spacing = 6 };
            devNameField.Children.Add(Label("اسم المطوّر"));
            devNameField.Children.Add(trialDevBox);
            StackPanel devPhoneField = new StackPanel { Spacing = 6 };
            devPhoneField.Children.Add(Label("رقم المطوّر"));
            devPhoneField.Children.Add(trialPhoneBox);
            devSection.Children.Add(TwoCol(devNameField, devPhoneField));
            devSection.Children.Add(Field("نص رسالة «الجهاز مش مطابق»", devMsgBox));
            devSection.Children.Add(deniedRow);

            // ---------- section 3a: subscription (machine-bound) ----------
            subBlock = new StackPanel { Spacing = 12 };
            StackPanel secExp = new StackPanel { Spacing = 10 };
            secExp.Children.Add(Divider());
            secExp.Children.Add(SectionHead("مدة الاشتراك"));
            secExp.Children.Add(Pair(licRDays, licDaysBox, 90));
            secExp.Children.Add(Pair(licRDate, licDateBox, 130));
            secExp.Children.Add(licRNone);
            subBlock.Children.Add(secExp);

            StackPanel secDevices = new StackPanel { Spacing = 10 };
            devCountText = Txt("0 من " + MaxDevices, TypeScale.Pill, Br(Palette.PillText), true);
            Control devPill = new Border
            {
                Background = Br(Palette.PillFill),
                BorderBrush = Br(Palette.PillBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 2, 9, 3),
                Child = devCountText
            };
            secDevices.Children.Add(Divider());
            secDevices.Children.Add(SectionHead("أجهزة العميل المسجّلة (Hardware ID)", devPill));
            devChipsEmpty = Txt("لسه مفيش أجهزة مسجّلة — دوس «بصمة الجهاز ده» لو بتبني على جهازك، أو «إضافة جهاز» لو عندك رقم جاهز.", 9.5f, HintBrush);
            devChipsEmpty.TextWrapping = TextWrapping.Wrap;
            devChips = new WrapPanel { FlowDirection = FlowDirection.RightToLeft };
            StackPanel chipsInner = new StackPanel { Spacing = 6 };
            chipsInner.Children.Add(devChipsEmpty);
            chipsInner.Children.Add(devChips);
            Border chipsFrame = new Border
            {
                Background = FieldBrush,
                BorderBrush = FieldBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 10, 10, 4)
            };
            chipsFrame.Child = chipsInner;
            secDevices.Children.Add(chipsFrame);
            secDevices.Children.Add(devButtons);
            secDevices.Children.Add(licBind);
            secDevices.Children.Add(licHint);
            secDevices.Children.Add(NoteBar("أوفلاين بالكامل: بيتحقق من التاريخ ومن بصمة الجهاز، ومفيش أي اتصال بسيرفر."));
            subBlock.Children.Add(secDevices);

            StackPanel secAfter = new StackPanel { Spacing = 10 };
            secAfter.Children.Add(Divider());
            secAfter.Children.Add(SectionHead("بعد انتهاء الاشتراك"));
            secAfter.Children.Add(LabelR("اللي يفتح لما المدة تخلص"));
            secAfter.Children.Add(licAfter);
            secAfter.Children.Add(licAfterUrl);
            secAfter.Children.Add(licAfterHtml);
            secAfter.Children.Add(licAfterMsg);
            subBlock.Children.Add(secAfter);

            // ---------- section 3b: trial ----------
            trialBlock = new StackPanel { Spacing = 12 };
            StackPanel secTrialDays = new StackPanel { Spacing = 10 };
            secTrialDays.Children.Add(Divider());
            secTrialDays.Children.Add(SectionHead("مدة التجربة"));
            secTrialDays.Children.Add(Pair(trialDaysLabel, trialDaysBox, 90));
            trialBlock.Children.Add(secTrialDays);

            StackPanel secWelcome = new StackPanel { Spacing = 10 };
            secWelcome.Children.Add(Divider());
            secWelcome.Children.Add(SectionHead("شاشة الترحيب"));
            secWelcome.Children.Add(trialWelcomeTitleLabel);
            secWelcome.Children.Add(trialWelcomeTitleBox);
            secWelcome.Children.Add(trialWelcomeLabel);
            secWelcome.Children.Add(trialWelcomeBox);
            StackPanel welcomeModeRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 22,
                HorizontalAlignment = HorizontalAlignment.Right,
                FlowDirection = FlowDirection.RightToLeft
            };
            welcomeModeRow.Children.Add(trialWelcomeOnce); welcomeModeRow.Children.Add(trialWelcomeAlways);
            secWelcome.Children.Add(LabelR("إمتى تظهر"));
            secWelcome.Children.Add(welcomeModeRow);
            secWelcome.Children.Add(Pair(trialWelcomeSecsLabel, trialWelcomeSecs, 90));
            secWelcome.Children.Add(trialVideoLabel);
            secWelcome.Children.Add(trialVideoBox);
            secWelcome.Children.Add(welcomePreviewRow);
            trialBlock.Children.Add(secWelcome);

            StackPanel secEnd = new StackPanel { Spacing = 10 };
            secEnd.Children.Add(Divider());
            secEnd.Children.Add(SectionHead("رسالة انتهاء التجربة"));
            secEnd.Children.Add(trialEndTitleLabel);
            secEnd.Children.Add(trialEndTitleBox);
            secEnd.Children.Add(trialMsgLabel);
            secEnd.Children.Add(trialMsgBox);
            secEnd.Children.Add(previewRow);
            secEnd.Children.Add(trialWaLabel);
            secEnd.Children.Add(trialWaBox);
            secEnd.Children.Add(trialWaMsgLabel);
            secEnd.Children.Add(trialWaMsgBox);
            trialBlock.Children.Add(secEnd);
            trialBlock.Children.Add(trialNote);

            // ---------- section 4: backups ----------
            bkFolderBox.HorizontalAlignment = HorizontalAlignment.Stretch;
            bkTimeBox.Width = 110;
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
            bkFolderRow.Children.Add(bkBrowse); bkFolderRow.Children.Add(bkFolderBox);
            bkKeepBox.Text = "5"; bkKeepBox.Width = 90;

            bkBlock = new StackPanel { Spacing = 10 };
            bkBlock.Children.Add(Divider());
            bkBlock.Children.Add(SectionHead("النسخ الاحتياطي"));
            bkBlock.Children.Add(LabelR("مجلد النسخ الاحتياطي الافتراضي (سيبه فاضي = البرنامج يسأل العميل أول فتح)"));
            bkBlock.Children.Add(bkFolderRow);
            bkBlock.Children.Add(Pair(LabelR("ساعة النسخة اليومية (HH:mm)"), bkTimeBox, 110));
            bkBlock.Children.Add(Pair(LabelR("عدد النسخ المحفوظة (1 = نسخة واحدة بتتبدل كل يوم)"), bkKeepBox, 90));

            // ---------- the card ----------
            StackPanel body = new StackPanel { Spacing = 18 };
            body.Children.Add(secSwitch);
            body.Children.Add(devSection);
            body.Children.Add(subBlock);
            body.Children.Add(trialBlock);
            body.Children.Add(bkBlock);

            licOffNote = NoteBar("الحماية مقفولة: البرنامج الناتج هيفتح عند أي عميل من غير مدة ومن غير بصمة جهاز. علّم الخانة اللي فوق عشان تظبط الاشتراك أو النسخة التجريبية.");
            licOffNote.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(licOffNote);

            Border card = Card();
            card.Padding = new Thickness(20);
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

            // This page exists to add the number in the field, so that is the blue one.
            Button devAdd = PrimaryButton("إضافة الجهاز", 140);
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
            devDelBtn = del;
            del.Click += (s, e) =>
            {
                int i = licDevList.SelectedIndex;
                if (i < 0) { devHint.Text = "اختار رقم من القايمة الأول."; return; }
                licDevList.Items.RemoveAt(i);
                UpdateDeviceLabel();
            };

            StackPanel addButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                FlowDirection = FlowDirection.RightToLeft
            };
            addButtons.Children.Add(devAdd); addButtons.Children.Add(devRead); addButtons.Children.Add(back);

            licDevList.Height = 108;
            licDevList.HorizontalAlignment = HorizontalAlignment.Stretch;
            licDevList.Background = FieldBrush;
            licDevList.BorderBrush = FieldBorderBrush;
            licDevList.BorderThickness = new Thickness(1);
            licDevList.CornerRadius = new CornerRadius(8);
            licDevList.FontFamily = MonoFont;
            licDevList.FontSize = 12;

            devListEmpty = Txt("مفيش أرقام مسجّلة لسه — أول رقم تضيفه هيظهر هنا، وتقدر تشيله بـ«حذف المحدد».", 9.5f, HintBrush);
            devListEmpty.TextWrapping = TextWrapping.Wrap;
            Border emptyFrame = new Border
            {
                Background = FieldBrush,
                BorderBrush = FieldBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 12, 12, 12),
                MinHeight = 48
            };
            emptyFrame.Child = devListEmpty;
            devListEmptyFrame = emptyFrame;

            StackPanel listBlock = new StackPanel { Spacing = 10 };
            listBlock.Children.Add(Divider());
            devPosText = Txt("0 من " + MaxDevices, TypeScale.Pill, Br(Palette.PillText), true);
            Control listPill = new Border
            {
                Background = Br(Palette.PillFill),
                BorderBrush = Br(Palette.PillBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 2, 9, 3),
                Child = devPosText
            };
            listBlock.Children.Add(SectionHead("الأرقام المسجّلة", listPill));
            listBlock.Children.Add(emptyFrame);
            listBlock.Children.Add(licDevList);
            StackPanel delRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            delRow.Children.Add(del);
            listBlock.Children.Add(delRow);
            listBlock.Children.Add(devHint);

            // The slot the new number takes, as a quiet caption under the section title.
            devTitle.FontSize = 9.5f;
            devTitle.FontWeight = FontWeight.Normal;
            devTitle.Foreground = HintBrush;

            StackPanel body = new StackPanel { Spacing = 14 };
            body.Children.Add(SectionHead("إضافة جهاز للاشتراك"));
            body.Children.Add(devTitle);
            StackPanel numberField = new StackPanel { Spacing = 6 };
            numberField.Children.Add(Label("رقم الجهاز (Hardware ID)"));
            numberField.Children.Add(devBox);
            numberField.Children.Add(Txt("16 رمز بالشكل ABCD-1234-EFGH-5678، وآخر رمز Checksum بيلقط أي غلطة في النسخ.", 9.5f, HintBrush));
            body.Children.Add(numberField);
            body.Children.Add(addButtons);
            body.Children.Add(listBlock);

            Border card = Card();
            card.Padding = new Thickness(20);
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
            if (devCountText != null) devCountText.Text = n + " من " + MaxDevices;
            if (devChips != null)
            {
                devChips.Children.Clear();
                foreach (object o in licDevList.Items) devChips.Children.Add(IdChip(o as string));
            }
            if (devChipsEmpty != null) devChipsEmpty.IsVisible = n == 0;
            if (devPosText != null) devPosText.Text = n + " من " + MaxDevices;
            if (devListEmptyFrame != null) devListEmptyFrame.IsVisible = n == 0;
            if (licDevList != null) licDevList.IsVisible = n > 0;
            if (devDelBtn != null) devDelBtn.IsEnabled = n > 0;
            devTitle.Text = "الجهاز رقم " + Math.Min(n + 1, MaxDevices) + " من " + MaxDevices;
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
            if (devSection != null) devSection.IsVisible = on;
            if (licOffNote != null) licOffNote.IsVisible = !on;
            licRDays.IsEnabled = licRDate.IsEnabled = licRNone.IsEnabled = on;
            licDaysBox.IsVisible = on && licRDays.IsChecked == true;
            licDateBox.IsVisible = on && licRDate.IsChecked == true;
            licBind.IsEnabled = on;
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
