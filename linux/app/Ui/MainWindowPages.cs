using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Shubbak.Design;
using Shubbak.Hwid;

namespace Shubbak.Ui
{
    public partial class MainWindow
    {
        static readonly int[] StepOrder = { 1, 2, 3, 4, 5, 6, 7, 8 };

        // ---------- step 1: kind ----------

        Control BuildTypePage()
        {
            typeLink = new OptionCard("رابط موقع", "موقع شغال على الإنترنت، البرنامج يفتحه في نافذة.", 216, 110);
            typeStatic = new OptionCard("ملفات HTML / CSS / JS", "موقع جاهز في مجلد، بيتحط جوه الـ EXE.", 216, 110);
            typePhp = new OptionCard("موقع PHP + قاعدة بيانات", "ملفات PHP وقاعدة البيانات في EXE واحد بدون XAMPP.", 216, 110);
            typeLink.Chosen += () => SetKind(Kind.Link);
            typeStatic.Chosen += () => SetKind(Kind.Static);
            typePhp.Chosen += () => SetKind(Kind.Php);

            StackPanel body = new StackPanel { Spacing = 12 };
            body.Children.Add(Txt("اختار نوع المشروع", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(Row(16, typeLink, typeStatic, typePhp));
            body.Children.Add(NoteBar("نسخة لينكس بتطلّع ملف EXE ويندوز واحد. تصدير أندرويد (APK / AAB) على ويندوز بس دلوقتي."));

            Border card = Card();
            card.Child = body;
            return card;
        }

        // ---------- step 2: project ----------

        Control BuildSitePage()
        {
            // link card
            StackPanel linkBody = new StackPanel { Spacing = 8 };
            linkBody.Children.Add(Txt("بيانات الموقع", TypeScale.CardTitle, TextBrush, true));
            linkBody.Children.Add(Label("رابط الموقع"));
            linkBody.Children.Add(urlBox);
            linkBody.Children.Add(Txt("لو نسيت https:// البرنامج هيضيفها لوحده.", TypeScale.OptionSub, HintBrush));
            linkBody.Children.Add(NoteBar("البرنامج بيفتح الموقع في نافذة لوحده، من غير شريط عناوين ولا أدوات."));
            Border linkCard = Card();
            linkCard.Child = linkBody;
            siteLinkCard = linkCard;

            // folder card
            StackPanel folderBody = new StackPanel { Spacing = 10 };
            folderBody.Children.Add(Txt("ملفات المشروع", TypeScale.CardTitle, TextBrush, true));
            folderBody.Children.Add(Label("مجلد الموقع (فيه index.html أو index.php)"));

            Button folderBtn = MakeButton("اختيار مجلد");
            folderBtn.VerticalAlignment = VerticalAlignment.Center;
            folderBtn.Click += async (s, e) => await PickFolder(folderBox);
            folderBox.MinWidth = 480;
            DockPanel folderRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(folderBtn, Dock.Left);
            folderRow.Children.Add(folderBtn);
            folderRow.Children.Add(folderBox);
            folderBody.Children.Add(folderRow);
            folderBody.Children.Add(scanLabel);
            folderBody.Children.Add(autoLabel);

            // SQL row
            Button sqlBtn = MakeButton("اختيار ملف");
            sqlBtn.VerticalAlignment = VerticalAlignment.Center;
            sqlBtn.Click += async (s, e) => await PickSql();
            sqlBox.MinWidth = 480;
            DockPanel sqlRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(sqlBtn, Dock.Left);
            sqlRow.Children.Add(sqlBtn);
            sqlRow.Children.Add(sqlBox);
            folderBody.Children.Add(Label("ملف قاعدة البيانات SQL (اختياري - بيتستورد أول تشغيل)"));
            folderBody.Children.Add(sqlRow);

            // database fields (PHP only)
            StackPanel db = new StackPanel { Spacing = 8 };
            dbNameBox.Width = 210; dbUserBox.Width = 210; dbPassBox.Width = 210;
            db.Children.Add(Row(14,
                new StackPanel { Spacing = 4, Children = { Label("اسم القاعدة"), dbNameBox } },
                new StackPanel { Spacing = 4, Children = { Label("المستخدم"), dbUserBox } },
                new StackPanel { Spacing = 4, Children = { Label("الباسورد (فاضي لو root)"), dbPassBox } }));
            dbPanel = db;
            folderBody.Children.Add(db);

            folderBody.Children.Add(NoteBar("بيفحص المشروع لوحده: نوعه، ملف SQL، وبيانات القاعدة من config.php."));
            Border folderCard = Card();
            folderCard.Child = folderBody;
            siteFolderCard = folderCard;

            StackPanel page = new StackPanel { Spacing = 14 };
            page.Children.Add(linkCard);
            page.Children.Add(folderCard);
            return page;
        }

        // ---------- step 3: engine ----------

        Control BuildEnginePage()
        {
            php83 = new OptionCard("PHP 8.3", "لينكس: 8.2.36 بس", 164, 74, false);
            php82 = new OptionCard("PHP 8.2", "موصى بها.", 164, 74);
            php81 = new OptionCard("PHP 8.1", "لينكس: 8.2.36 بس", 164, 74, false);
            php74 = new OptionCard("PHP 7.4", "ويندوز 7 و 8 (قاعدة 10.4).", 164, 74, false);
            php82.Selected = true;

            StackPanel body = new StackPanel { Spacing = 12 };
            body.Children.Add(Txt("نسخة PHP", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(Row(14, php83, php82, php81, php74));

            body.Children.Add(Label("مجلد PHP جاهز (اختياري - فاضي = تحميل تلقائي من php.net)"));
            Button phpBtn = MakeButton("اختيار مجلد");
            phpBtn.VerticalAlignment = VerticalAlignment.Center;
            phpBtn.Click += async (s, e) => await PickFolder(phpDirBox);
            phpDirBox.MinWidth = 480;
            DockPanel phpRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(phpBtn, Dock.Left);
            phpRow.Children.Add(phpBtn);
            phpRow.Children.Add(phpDirBox);
            body.Children.Add(phpRow);

            body.Children.Add(Label("مجلد MariaDB / MySQL جاهز (اختياري - فاضي = تحميل تلقائي)"));
            Button mariaBtn = MakeButton("اختيار مجلد");
            mariaBtn.VerticalAlignment = VerticalAlignment.Center;
            mariaBtn.Click += async (s, e) => await PickFolder(mariaDirBox);
            mariaDirBox.MinWidth = 480;
            DockPanel mariaRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(mariaBtn, Dock.Left);
            mariaRow.Children.Add(mariaBtn);
            mariaRow.Children.Add(mariaDirBox);
            body.Children.Add(mariaRow);

            body.Children.Add(NoteBar("PHP و MariaDB بيتنزّلوا مرة واحدة وقت الإنشاء ويفضلوا في الكاش. التحميل ده بيحصل على الجهاز، والناتج ملف ويندوز."));

            Border card = Card();
            card.Child = body;
            return card;
        }

        // ---------- step 4: logo ----------

        Control BuildLogoPage()
        {
            logoBuiltIn = new OptionCard("لوجو جاهز", "لوجو شبّاك الأزرق، مظبوط على المربع كامل.", 216, 86);
            logoFile = new OptionCard("صورة من جهازي", "اختار صورة PNG أو JPG أو ICO.", 216, 86);
            logoLink = new OptionCard("لينك صورة", "لينكس: صورة من الجهاز بس", 216, 86, false);
            logoBuiltIn.Selected = true;
            logoFile.Chosen += async () => await PickIcon();

            Button changeBtn = MakeButton("تغيير الصورة");
            changeBtn.VerticalAlignment = VerticalAlignment.Center;
            changeBtn.Click += async (s, e) => await PickIcon();

            DockPanel chipRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(iconPreview, Dock.Right);
            DockPanel.SetDock(changeBtn, Dock.Left);
            iconPreview.Margin = new Thickness(10, 0, 10, 0);
            changeBtn.Margin = new Thickness(0, 0, 0, 0);
            chipRow.Children.Add(iconPreview);
            chipRow.Children.Add(changeBtn);
            chipRow.Children.Add(iconLabel);

            StackPanel body = new StackPanel { Spacing = 12 };
            body.Children.Add(Txt("مصدر اللوجو", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(Row(16, logoBuiltIn, logoFile, logoLink));
            body.Children.Add(chipRow);
            Border card = Card();
            card.Child = body;

            StackPanel sizeBody = new StackPanel { Spacing = 6 };
            sizeBody.Children.Add(Txt("مقاس الصورة المفضل", TypeScale.CardTitle, TextBrush, true));
            sizeBody.Children.Add(Txt("مربعة PNG بخلفية شفافة، 512×512 بكسل أو أكبر (أقل حاجة 128×128).", TypeScale.OptionSub, HintBrush));
            sizeBody.Children.Add(Txt("بيقبل: PNG / JPG / BMP / GIF / ICO - وأي صورة كبيرة بتتصغّر تلقائي.", TypeScale.OptionSub, HintBrush));
            Border sizeCard = Card();
            sizeCard.Child = sizeBody;

            StackPanel page = new StackPanel { Spacing = 14 };
            page.Children.Add(card);
            page.Children.Add(sizeCard);
            return page;
        }

        // ---------- step 5: start screen ----------

        Control BuildSplashPage()
        {
            // live preview of the generated app's start screen
            Border preview = new Border
            {
                Width = 190, Height = 230,
                CornerRadius = new CornerRadius(10),
                BorderBrush = CardBorderBrush, BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(C(unchecked((int)0xFF091A2F)), 0),
                        new GradientStop(C(unchecked((int)0xFF040C18)), 1)
                    }
                },
                VerticalAlignment = VerticalAlignment.Top
            };
            StackPanel previewBody = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Image previewLogo = new Image { Width = 58, Height = 58, Source = IconBitmap(icoBytes), HorizontalAlignment = HorizontalAlignment.Center };
            previewCredit = Txt("", 8, TextBrush, true);
            previewCredit.TextAlignment = TextAlignment.Center;
            previewPhone = Txt("", 8, Br(Palette.BlueLight));
            previewPhone.TextAlignment = TextAlignment.Center;
            previewPhone.FontFamily = MonoFont;
            TextBlock caption = Txt("معاينة شاشة البداية", TypeScale.OptionSub, HintBrush);
            caption.TextAlignment = TextAlignment.Center;
            previewBody.Children.Add(previewLogo);
            previewBody.Children.Add(previewCredit);
            previewBody.Children.Add(previewPhone);
            preview.Child = new StackPanel
            {
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { previewBody, caption }
            };

            splashLogo = new OptionCard("شعار + كريديت", "الشعار في النص مع اسمك ورقمك.", 150, 92);
            splashImage = new OptionCard("صورة من جهازي", "لينكس: لوجو + كريديت بس", 150, 92, false);
            splashSite = new OptionCard("موقع يفتح الأول", "لينكس: مش متاح", 150, 92, false);
            splashLogo.Selected = true;

            StackPanel splashBody = new StackPanel { Spacing = 12 };
            splashBody.Children.Add(Txt("شكل شاشة البداية", TypeScale.CardTitle, TextBrush, true));
            splashBody.Children.Add(Row(8, splashLogo, splashImage, splashSite));
            splashBody.Children.Add(NoteBar("نسخة لينكس بتعمل شاشة البداية بالشعار والكريديت. صورة كاملة أو صفحة تمهيدية على ويندوز بس دلوقتي."));
            Border splashCard = Card(502);
            splashCard.Child = splashBody;

            StackPanel creditBody = new StackPanel { Spacing = 8 };
            creditBody.Children.Add(Txt("اسمك ورقم تليفونك", TypeScale.CardTitle, TextBrush, true));
            creditBody.Children.Add(Txt("بيظهروا تحت الشعار في شاشة البداية.", TypeScale.OptionSub, HintBrush));
            creditBox.Width = 292;
            phoneBox.Width = 166;
            creditBody.Children.Add(Row(16,
                new StackPanel { Spacing = 4, Children = { Label("الاسم"), creditBox } },
                new StackPanel { Spacing = 4, Children = { Label("رقم التليفون"), phoneBox } }));
            creditBox.TextChanged += (s, e) => { RefreshFooter(); RefreshPreview(); };
            phoneBox.TextChanged += (s, e) => { RefreshFooter(); RefreshPreview(); };
            Border creditCard = Card(502);
            creditCard.Child = creditBody;

            StackPanel right = new StackPanel { Spacing = 14 };
            right.Children.Add(splashCard);
            right.Children.Add(creditCard);

            StackPanel page = new StackPanel { Spacing = 14 };
            page.Children.Add(Row(16, right, preview));
            return page;
        }

        TextBlock previewCredit, previewPhone;

        void RefreshPreview()
        {
            if (previewCredit == null) return;
            previewCredit.Text = (creditBox.Text ?? "").Trim();
            previewPhone.Text = (phoneBox.Text ?? "").Trim();
        }

        // ---------- step 8: build ----------

        Control BuildBuildPage()
        {
            summaryKind = SummaryLine();
            summarySource = SummaryLine();
            summaryIcon = SummaryLine();
            summaryCredit = SummaryLine();
            summaryPhone = SummaryLine();
            summaryName = SummaryLine();
            summaryLic = SummaryLine();
            summarySrv = SummaryLine();
            summaryEngine = SummaryLine();

            StackPanel body = new StackPanel { Spacing = 8 };
            body.Children.Add(Txt("ملخص الإعدادات", TypeScale.CardTitle, TextBrush, true));
            body.Children.Add(summaryKind);
            body.Children.Add(summarySource);
            body.Children.Add(summaryEngine);
            body.Children.Add(summaryIcon);
            body.Children.Add(summaryCredit);
            body.Children.Add(summaryPhone);
            body.Children.Add(summaryName);
            body.Children.Add(summaryLic);
            body.Children.Add(summarySrv);
            body.Children.Add(new Border { Height = 1, Background = CardBorderBrush, Margin = new Thickness(0, 6, 0, 6) });
            body.Children.Add(Label("اسم البرنامج (بيتكتب في اسم الملف الناتج)"));
            nameBox.Width = 320;
            nameBox.HorizontalAlignment = HorizontalAlignment.Right;
            body.Children.Add(new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { nameBox } });
            Border sumCard = Card();
            sumCard.Child = body;

            buildButton.Content = Txt(Copy.StartBuild, TypeScale.BuildButton, OnBlueBrush, true);
            buildButton.Background = BlueBrush;
            buildButton.BorderBrush = BlueBrush;
            buildButton.BorderThickness = new Thickness(0);
            buildButton.Width = 270;
            buildButton.Click += async (s, e) => await StartBuild();

            progress.Foreground = BlueBrush;
            progress.Background = Br(Palette.Field);
            statusLabel.TextAlignment = TextAlignment.Right;

            StackPanel buildBody = new StackPanel { Spacing = 10 };
            buildBody.Children.Add(buildButton);
            buildBody.Children.Add(progress);
            buildBody.Children.Add(statusLabel);
            buildBody.Children.Add(logBox);
            Border buildCard = Card();
            buildCard.Child = buildBody;

            StackPanel page = new StackPanel { Spacing = 14 };
            page.Children.Add(sumCard);
            page.Children.Add(buildCard);
            return page;
        }

        static TextBlock SummaryLine()
        {
            return Txt("", TypeScale.FieldLabel, TextBrush);
        }

        void RefreshSummary()
        {
            if (summaryKind == null) return;
            string kindText = kind == Kind.Link ? "رابط موقع" : kind == Kind.Php ? "موقع PHP + قاعدة بيانات" : "ملفات HTML / CSS / JS";
            string source = kind == Kind.Link ? (urlBox.Text ?? "").Trim() : (folderBox.Text ?? "").Trim();
            if (source.Length == 0) source = "—";
            summaryKind.Text = "نوع المشروع: " + kindText;
            summarySource.Text = "المصدر: " + source;
            summaryEngine.Text = "المحرك: PHP 8.2.36" + (kind == Kind.Php ? " + MariaDB" : " (من غير قاعدة بيانات)");
            summaryIcon.Text = "اللوجو: " + (iconLabel.Text ?? "");
            summaryCredit.Text = "الاسم: " + (creditBox.Text ?? "").Trim();
            summaryPhone.Text = "التليفون: " + (phoneBox.Text ?? "").Trim();
            string nm = (nameBox.Text ?? "").Trim();
            summaryName.Text = "اسم البرنامج: " + (nm.Length > 0 ? nm : SuggestedName());
            if (licEnable.IsChecked == true)
            {
                System.Collections.Generic.List<string> ids = DeviceIds();
                string hwid = ids.Count > 0 ? Fingerprint.Format(ids[0]) : "";
                string dur = licRDays.IsChecked == true ? Num(licDaysBox.Text, 30) + " يوم" : licRDate.IsChecked == true ? "لحد " + (licDateBox.Text ?? "").Trim() : "من غير مدة";
                summaryLic.Text = "الاشتراك: " + dur + (hwid.Length > 0 ? " • مربوط بجهاز " + hwid + (ids.Count > 1 ? " (+" + (ids.Count - 1) + " كمان)" : "") : " • مش مربوط بجهاز");
            }
            else summaryLic.Text = "الاشتراك: مقفول";
            summarySrv.Text = "وضع السيرفر: " + (lanCheck.IsChecked == true ? "شغال - بورت " + Num(lanPort.Text, 8080) + (lanAuto.IsChecked == true ? " (تلقائي)" : "") : "مقفول");
        }

        // ---------- wizard ----------

        void SetKind(Kind k)
        {
            kind = k;
            if (typeLink != null)
            {
                typeLink.Selected = k == Kind.Link;
                typeStatic.Selected = k == Kind.Static;
                typePhp.Selected = k == Kind.Php;
            }
            if (siteLinkCard != null)
            {
                siteLinkCard.IsVisible = k == Kind.Link;
                siteFolderCard.IsVisible = k != Kind.Link;
                dbPanel.IsVisible = k == Kind.Php;
            }
            wizHint.Text = "";
        }

        void ShowStep(int n)
        {
            step = n;
            for (int i = 1; i < pages.Length; i++)
                if (pages[i] != null) pages[i].IsVisible = i == n;

            int pos = Array.IndexOf(StepOrder, n);
            for (int i = 0; i < navItems.Length; i++)
            {
                int num = Steps.Numbers[i];
                int itemPos = Array.IndexOf(StepOrder, num);
                navItems[i].ActiveItem = num == n;
                navItems[i].Done = itemPos >= 0 && itemPos < pos;
            }

            backBtn.IsVisible = pos > 0;
            nextBtn.IsVisible = pos >= 0 && pos < StepOrder.Length - 1;
            nextBtn.Content = Txt(pos == StepOrder.Length - 2 ? Copy.NextToBuild : Copy.Next, TypeScale.WizButton, OnBlueBrush, true);
            if (n == 8) RefreshSummary();
            wizHint.Text = "";
        }

        void GoNext()
        {
            int pos = Array.IndexOf(StepOrder, step);
            if (pos < 0) pos = 0;
            wizHint.Text = "";
            if (step == 2)
            {
                if (kind == Kind.Link && (urlBox.Text ?? "").Trim().Length == 0) { wizHint.Text = "اكتب رابط الموقع الأول."; return; }
                if (kind != Kind.Link && !Directory.Exists((folderBox.Text ?? "").Trim())) { wizHint.Text = "اختار مجلد الموقع الأول."; return; }
            }
            if (step == 5 && (creditBox.Text ?? "").Trim().Length == 0) { wizHint.Text = "اكتب الاسم اللي يظهر في شاشة البداية."; return; }
            if (step == 6)
            {
                string problem = ValidateLicenseStep();
                if (problem.Length > 0) { wizHint.Text = problem; return; }
            }
            ShowStep(StepOrder[Math.Min(StepOrder.Length - 1, pos + 1)]);
        }

        void GoBack()
        {
            int pos = Array.IndexOf(StepOrder, step);
            ShowStep(StepOrder[Math.Max(0, pos - 1)]);
        }

        string SuggestedName()
        {
            if (kind == Kind.Link)
            {
                try { return new Uri(NormalizeUrl((urlBox.Text ?? "").Trim())).Host.Replace("www.", ""); } catch { return "app"; }
            }
            string p = (folderBox.Text ?? "").Trim();
            try { return p.Length > 0 ? new DirectoryInfo(p).Name : "app"; } catch { return "app"; }
        }

        static string NormalizeUrl(string url)
        {
            if (url.StartsWith("http://") || url.StartsWith("https://")) return url;
            return "https://" + url;
        }
    }
}
