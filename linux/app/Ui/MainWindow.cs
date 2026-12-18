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

namespace Shubbak.Ui
{
    public partial class MainWindow
    {
        enum Kind { Link, Static, Php }

        Kind kind = Kind.Link;
        int step = 1;
        SiteScan scan;
        byte[] icoBytes;
        string lastOutput;

        // ----- controls shared across pages -----
        readonly TextBox urlBox = MakeBox("مثال: google.com");
        readonly TextBox folderBox = MakeBox("اسحب مجلد الموقع هنا، أو اضغط اختيار مجلد");
        readonly TextBox sqlBox = MakeBox("ملف SQL لو موجود (مش إجباري)");
        readonly TextBox dbNameBox = MakeBox("اسم القاعدة (بيتقرأ لوحده)");
        readonly TextBox dbUserBox = MakeBox("root");
        readonly TextBox dbPassBox = MakeBox("الباسورد (فاضي لو root)", true);
        readonly TextBox phpDirBox = MakeBox("فاضي = تحميل تلقائي من php.net");
        readonly TextBox mariaDirBox = MakeBox("فاضي = تحميل تلقائي");
        readonly TextBox creditBox = MakeBox(Copy.DefaultCredit);
        readonly TextBox phoneBox = MakeBox(Copy.DefaultPhone);
        readonly TextBox nameBox = MakeBox("اسم البرنامج (فاضي = اسم المجلد أو الدومين)");
        readonly TextBox logBox = new TextBox
        {
            IsReadOnly = true, AcceptsReturn = true, Height = 96,
            FontFamily = MonoFont, FontSize = 11,
            Background = FieldBrush, Foreground = MutedBrush,
            BorderBrush = FieldBorderBrush, BorderThickness = new Thickness(1),
            TextWrapping = TextWrapping.NoWrap
        };

        readonly TextBlock scanLabel = Txt("", 9, GreenBrush);
        readonly TextBlock autoLabel = Txt("", 9, GreenBrush);
        readonly TextBlock statusLabel = Txt("", 10, TextBrush);
        readonly TextBlock wizHint = Txt("", 9, RedBrush);
        readonly TextBlock iconLabel = Txt("الأيقونة الافتراضية", 9, MutedBrush);
        readonly Image iconPreview = new Image { Width = 42, Height = 42, Stretch = Stretch.Uniform };
        readonly ProgressBar progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 8, Value = 0, IsVisible = false };
        readonly Button buildButton = new Button { Height = 48, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Center };
        readonly Button nextBtn = MakeButton(Copy.Next);
        readonly Button backBtn = MakeButton(Copy.Back);

        OptionCard typeLink, typeStatic, typePhp;
        OptionCard php83, php82, php81, php74;
        OptionCard logoBuiltIn, logoFile, logoLink;
        OptionCard splashLogo, splashImage, splashSite;
        NavItem[] navItems;
        Control[] pages;
        Control siteLinkCard, siteFolderCard, dbPanel;
        Control splashImageRow, splashSiteRow;
        TextBlock summaryKind, summarySource, summaryCredit, summaryPhone, summaryName, summaryEngine, summaryIcon;

        public MainWindow() : this(1, 0) { }

        public MainWindow(int startSection, int startKind)
        {
            Title = "شبّاك v" + AppVersion + " — لينكس";
            Width = Metrics.WindowWidth;
            Height = Metrics.WindowHeight;
            MinWidth = Metrics.MinWindowWidth;
            MinHeight = Metrics.MinWindowHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgBrush;
            FontFamily = UiFont;
            // Windows-style chrome: the window draws its own title bar and buttons so
            // the controls look the same as the Windows build instead of the desktop's.
            SystemDecorations = SystemDecorations.None;
            CanResize = true;
            icoBytes = LoadEmbeddedIco();
            Icon = IconWindow(icoBytes);
            creditBox.Text = Copy.DefaultCredit;
            phoneBox.Text = Copy.DefaultPhone;

            Grid root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
            Control titleBar = BuildTitleBar();
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            Grid body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,212") };
            Grid.SetRow(body, 1);

            Grid contentHost = new Grid();
            contentHost.Children.Add(new Backdrop());
            pageHost = new Grid { Margin = new Thickness(24, 24, 24, 12) };
            contentHost.Children.Add(pageHost);
            Grid.SetColumn(contentHost, 0);
            body.Children.Add(contentHost);

            Control sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 1);
            body.Children.Add(sidebar);

            root.Children.Add(body);
            Control wiz = BuildWizardBar();
            Grid.SetRow(wiz, 2);
            root.Children.Add(wiz);
            Content = root;

            BuildPages();
            RefreshFooter();
            RefreshPreview();
            if (Program.Demo)
            {
                urlBox.Text = "mystore.com";
                folderBox.Text = "/home/samy/htdocs/mystore";
                nameBox.Text = "mystore";
            }
            if (startKind >= 0 && startKind <= 2) SetKind((Kind)startKind);
            ShowStep(startSection);
            Log("شبّاك لينكس — جاهز. اختار نوع المشروع واضغط التالي.");
        }

        Grid pageHost;

        // ---------- Windows-style title bar ----------

        Control BuildTitleBar()
        {
            Grid bar = new Grid
            {
                Height = 32,
                Background = Br(Palette.Sidebar),
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };
            bar.PointerPressed += (s, e) =>
            {
                if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
            };
            bar.DoubleTapped += (s, e) => ToggleMaximize();

            DockPanel left = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 0, 0, 0) };
            Image icon = new Image { Width = 16, Height = 16, Source = IconBitmap(icoBytes, 16), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(icon, BitmapInterpolationMode.HighQuality);
            DockPanel.SetDock(icon, Dock.Left);
            TextBlock title = Txt(Title ?? "", 11, MutedBrush);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(8, 0, 0, 0);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.TextAlignment = TextAlignment.Left;
            left.Children.Add(icon);
            left.Children.Add(title);
            Grid.SetColumn(left, 0);
            bar.Children.Add(left);

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(TitleButton("\u2500", false, () => WindowState = WindowState.Minimized));
            buttons.Children.Add(TitleButton("\u25A1", false, () => ToggleMaximize()));
            buttons.Children.Add(TitleButton("\u2715", true, () => Close()));
            Grid.SetColumn(buttons, 1);
            bar.Children.Add(buttons);
            return bar;
        }

        void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        Border TitleButton(string glyph, bool isClose, Action action)
        {
            TextBlock mark = Txt(glyph, 11, TextBrush);
            mark.TextAlignment = TextAlignment.Center;
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.VerticalAlignment = VerticalAlignment.Center;
            Border b = new Border
            {
                Width = 46,
                Height = 32,
                Background = Brushes.Transparent,
                Child = mark
            };
            b.PointerEntered += (s, e) => b.Background = Br(isClose ? unchecked((int)0xFFE81123) : unchecked((int)0xFF1A2A40));
            b.PointerExited += (s, e) => b.Background = Brushes.Transparent;
            b.PointerPressed += (s, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) action(); };
            return b;
        }

        static WindowIcon IconWindow(byte[] ico)
        {
            try
            {
                SkiaSharp.SKBitmap bmp = IcoTools.PreviewOf(ico);
                if (bmp == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (SkiaSharp.SKImage img = SkiaSharp.SKImage.FromBitmap(bmp))
                    using (SkiaSharp.SKData data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                        ms.Write(data.ToArray(), 0, (int)data.Size);
                    ms.Position = 0;
                    return new WindowIcon(ms);
                }
            }
            catch { return null; }
        }

        // ---------- sidebar ----------

        Control BuildSidebar()
        {
            Grid side = new Grid
            {
                Background = SidebarBrush,
                RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto")
            };

            DockPanel brand = new DockPanel { Margin = new Thickness(12, 20, 12, 0), LastChildFill = true };
            Image logo = new Image { Width = 40, Height = 40, Stretch = Stretch.Uniform, Source = IconBitmap(icoBytes, 48) };
            RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
            DockPanel.SetDock(logo, Dock.Right);
            StackPanel brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Spacing = 1 };
            brandText.Children.Add(Txt(Copy.AppName, TypeScale.Brand, TextBrush, true));
            brandText.Children.Add(Txt(Copy.VersionPrefix + AppVersion, TypeScale.BrandVersion, OrangeBrush));
            brand.Children.Add(logo);
            brand.Children.Add(brandText);
            Grid.SetRow(brand, 0);
            side.Children.Add(brand);

            StackPanel nav = new StackPanel { Margin = new Thickness(0, 24, 0, 0), Spacing = 4 };
            navItems = new NavItem[Steps.All.Length];
            for (int i = 0; i < Steps.All.Length; i++)
            {
                navItems[i] = new NavItem(Steps.All[i], Steps.Numbers[i]);
                nav.Children.Add(navItems[i]);
            }
            // The subscription and server-mode steps are Windows-only features.
            navItems[5].IsStepEnabled = false;
            navItems[6].IsStepEnabled = false;

            TextBlock about = Txt(Copy.About, TypeScale.FieldLabel, MutedBrush);
            about.TextAlignment = TextAlignment.Center;
            about.Margin = new Thickness(0, 10, 0, 0);
            about.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
            about.PointerPressed += (s, e) => ShowAbout();
            nav.Children.Add(about);
            Grid.SetRow(nav, 1);
            side.Children.Add(nav);

            StackPanel foot = new StackPanel { Spacing = 2, Margin = new Thickness(8, 0, 8, 14), VerticalAlignment = VerticalAlignment.Bottom };
            sideCreditName = Txt("", TypeScale.OptionSub, Br(Palette.FooterText), true);
            sideCreditName.TextAlignment = TextAlignment.Center;
            sideCreditPhone = Txt("", TypeScale.OptionSub, BlueBrush);
            sideCreditPhone.TextAlignment = TextAlignment.Center;
            sideCreditPhone.FontFamily = MonoFont;
            foot.Children.Add(sideCreditName);
            foot.Children.Add(sideCreditPhone);
            Grid.SetRow(foot, 3);
            side.Children.Add(foot);

            return new Border
            {
                BorderBrush = Br(Palette.SidebarLine),
                BorderThickness = new Thickness(1, 0, 0, 0),
                Child = side
            };
        }

        TextBlock sideCreditName, sideCreditPhone;

        void RefreshFooter()
        {
            sideCreditName.Text = (creditBox.Text ?? "").Trim();
            sideCreditPhone.Text = (phoneBox.Text ?? "").Trim();
        }

        // ---------- bottom wizard bar ----------

        Control BuildWizardBar()
        {
            DockPanel bar = new DockPanel
            {
                Height = Metrics.WizardBarHeight,
                Background = SidebarBrush,
                LastChildFill = true
            };

            nextBtn.Width = 150;
            nextBtn.Height = 42;
            nextBtn.Background = BlueBrush;
            nextBtn.BorderBrush = BlueBrush;
            nextBtn.BorderThickness = new Thickness(0);
            nextBtn.CornerRadius = new CornerRadius(6);
            nextBtn.Margin = new Thickness(12, 11, 16, 11);
            nextBtn.Content = Txt(Copy.Next, TypeScale.WizButton, OnBlueBrush, true);
            nextBtn.Click += (s, e) => GoNext();

            backBtn.Width = 150;
            backBtn.Height = 42;
            backBtn.Background = CardBrush;
            backBtn.BorderBrush = CardBorderBrush;
            backBtn.BorderThickness = new Thickness(1);
            backBtn.CornerRadius = new CornerRadius(6);
            backBtn.Margin = new Thickness(12, 11, 0, 11);
            backBtn.Content = Txt(Copy.Back, TypeScale.WizButton, TextBrush, true);
            backBtn.Click += (s, e) => GoBack();

            DockPanel.SetDock(nextBtn, Dock.Right);
            DockPanel.SetDock(backBtn, Dock.Right);
            bar.Children.Add(nextBtn);
            bar.Children.Add(backBtn);

            wizHint.TextAlignment = TextAlignment.Center;
            wizHint.VerticalAlignment = VerticalAlignment.Center;
            wizHint.Margin = new Thickness(16, 0, 16, 0);
            bar.Children.Add(wizHint);
            return bar;
        }

        // ---------- page scaffolding ----------

        Control Page(int stepNumber, params Control[] blocks)
        {
            StackPanel column = new StackPanel
            {
                Width = Metrics.PageWidth,
                Spacing = 14,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            column.Children.Add(Header(stepNumber));
            foreach (Control c in blocks) column.Children.Add(c);

            ScrollViewer scroll = new ScrollViewer
            {
                Content = column,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            };
            return scroll;
        }

        Control Header(int stepNumber)
        {
            string title, sub;
            Copy.Header(stepNumber, out title, out sub);

            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 0, 2)
            };
            TextBlock t = Txt(title, TypeScale.PageTitle, TextBrush, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(t);
            Control pill = Pill(Copy.StepPill(stepNumber));
            pill.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(pill);

            StackPanel head = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 4) };
            head.Children.Add(row);
            head.Children.Add(Txt(sub, TypeScale.PageSub, MutedBrush));
            return head;
        }

        static StackPanel Row(double spacing, params Control[] items)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = spacing,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            foreach (Control c in items) row.Children.Add(c);
            return row;
        }

        void BuildPages()
        {
            pages = new Control[9];
            pages[1] = Page(1, BuildTypePage());
            pages[2] = Page(2, BuildSitePage());
            pages[3] = Page(3, BuildEnginePage());
            pages[4] = Page(4, BuildLogoPage());
            pages[5] = Page(5, BuildSplashPage());
            pages[8] = Page(8, BuildBuildPage());
            for (int i = 1; i < pages.Length; i++)
            {
                if (pages[i] == null) continue;
                pages[i].IsVisible = false;
                pageHost.Children.Add(pages[i]);
            }
        }
    }
}
