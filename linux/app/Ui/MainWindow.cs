using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Shubbak.Ui
{
    public class MainWindow : Window
    {
        private readonly TextBox pathBox = new TextBox { Watermark = "مسار المجلد أو رابط الموقع", FontSize = 15 };
        private readonly TextBlock scanLabel = new TextBlock { Text = "", TextWrapping = TextWrapping.Wrap, Opacity = 0.75, FontSize = 13 };
        private readonly TextBox creditBox = new TextBox { Text = "Samy Ahmed", FontSize = 15 };
        private readonly TextBox phoneBox = new TextBox { Text = "01508090753", FontSize = 15 };
        private readonly TextBox nameBox = new TextBox { Text = "", FontSize = 15, Watermark = "اسم البرنامج (اختياري)" };
        private readonly Image iconPreview = new Image { Width = 56, Height = 56 };
        private readonly TextBlock iconLabel = new TextBlock { Text = "الأيقونة الافتراضية", VerticalAlignment = VerticalAlignment.Center, FontSize = 13, Opacity = 0.75 };
        private readonly ProgressBar progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 10, IsVisible = false };
        private readonly TextBox logBox = new TextBox { IsReadOnly = true, AcceptsReturn = true, Height = 96, FontFamily = new FontFamily("monospace"), FontSize = 12, TextWrapping = TextWrapping.NoWrap };
        private readonly Button buildButton = new Button { Content = "ابدأ الإنشاء", FontSize = 18, Padding = new Thickness(28, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly TextBlock statusLabel = new TextBlock { Text = "", TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        private readonly RadioButton linkRadio = new RadioButton { Content = "رابط موقع", IsChecked = true, GroupName = "kind" };
        private readonly RadioButton staticRadio = new RadioButton { Content = "مجلد ملفات (HTML)", GroupName = "kind" };
        private readonly RadioButton phpRadio = new RadioButton { Content = "مشروع PHP + MySQL", GroupName = "kind" };
        private readonly TextBox urlBox = new TextBox { Watermark = "https://example.com", FontSize = 15, IsVisible = false };
        private readonly TextBox dbNameBox = new TextBox { FontSize = 14, Watermark = "اسم القاعدة" };
        private readonly TextBox dbUserBox = new TextBox { FontSize = 14, Watermark = "اليوزر" };
        private readonly TextBox dbPassBox = new TextBox { FontSize = 14, Watermark = "الباسورد", PasswordChar = '*' };
        private readonly StackPanel dbPanel;
        private readonly StackPanel pathPanel;
        private byte[] icoBytes;
        private SiteScan scan;
        private string lastOutput;

        public MainWindow()
        {
            Title = "شبّاك — لينكس";
            Width = 980; Height = 760;
            MinWidth = 820; MinHeight = 640;
            FlowDirection = FlowDirection.RightToLeft;
            Background = new SolidColorBrush(Color.Parse("#F4F6F8"));

            icoBytes = LoadEmbeddedIco();

            linkRadio.IsCheckedChanged += (s, e) => RefreshKind();
            staticRadio.IsCheckedChanged += (s, e) => RefreshKind();
            phpRadio.IsCheckedChanged += (s, e) => RefreshKind();

            var pickFolder = new Button { Content = "اختيار مجلد…", Padding = new Thickness(16, 8) };
            pickFolder.Click += async (s, e) => await PickFolder();

            var pickIcon = new Button { Content = "تغيير الأيقونة…", Padding = new Thickness(16, 8) };
            pickIcon.Click += async (s, e) => await PickIcon();

            pathPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            pathPanel.Children.Add(pathBox);
            pathPanel.Children.Add(pickFolder);
            pathBox.Width = 520;

            dbPanel = new StackPanel { Spacing = 8, IsVisible = false };
            dbPanel.Children.Add(Label("قاعدة البيانات"));
            var dbRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            dbNameBox.Width = 200; dbUserBox.Width = 150; dbPassBox.Width = 150;
            dbRow.Children.Add(dbNameBox); dbRow.Children.Add(dbUserBox); dbRow.Children.Add(dbPassBox);
            dbPanel.Children.Add(dbRow);

            var iconRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
            iconRow.Children.Add(iconPreview);
            iconRow.Children.Add(iconLabel);
            iconRow.Children.Add(pickIcon);
            ShowIcon(icoBytes);

            var kindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22 };
            kindRow.Children.Add(linkRadio); kindRow.Children.Add(staticRadio); kindRow.Children.Add(phpRadio);

            var urlRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            urlBox.Width = 520;
            urlRow.Children.Add(urlBox);

            var outRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
            outRow.Children.Add(new CheckBox { Content = "برنامج ويندوز EXE", IsChecked = true, IsEnabled = false });
            outRow.Children.Add(new TextBlock { Text = "APK / AAB: قيد العمل على لينكس", Opacity = 0.55, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });

            buildButton.Click += async (s, e) => await StartBuild();

            buildButton.Classes.Add("accent");

            var head = new StackPanel { Spacing = 2, Margin = new Thickness(24, 20, 24, 8) };
            head.Children.Add(new TextBlock { Text = "شبّاك", FontSize = 30, FontWeight = FontWeight.Bold });
            head.Children.Add(new TextBlock { Text = "حوّل موقعك لبرنامج جاهز — نسخة لينكس", FontSize = 14, Opacity = 0.7 });

            var mid = new StackPanel { Spacing = 14, Margin = new Thickness(24, 4, 24, 8) };
            mid.Children.Add(Card("١. المدخل", kindRow, urlRow, pathPanel, scanLabel, dbPanel));
            mid.Children.Add(Card("٢. بيانات البرنامج", Field("الاسم اللي يظهر في شاشة البداية", creditBox), Field("رقم التليفون (اختياري)", phoneBox), Field("اسم البرنامج", nameBox), iconRow));
            mid.Children.Add(Card("٣. الناتج", outRow));

            var foot = new StackPanel { Spacing = 8, Margin = new Thickness(24, 0, 24, 20) };
            foot.Children.Add(buildButton);
            foot.Children.Add(progress);
            foot.Children.Add(statusLabel);
            foot.Children.Add(logBox);

            var midScroll = new ScrollViewer { Content = mid };
            var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
            Grid.SetRow(head, 0);
            Grid.SetRow(midScroll, 1);
            Grid.SetRow(foot, 2);
            grid.Children.Add(head);
            grid.Children.Add(midScroll);
            grid.Children.Add(foot);
            Content = grid;
            RefreshKind();
            Log("شبّاك لينكس — جاهز. اختار المدخل واضغط ابدأ الإنشاء.");
        }

        private static TextBlock Label(string t) { return new TextBlock { Text = t, FontWeight = FontWeight.SemiBold, FontSize = 14 }; }

        private static Border Card(string title, params Control[] items)
        {
            var sp = new StackPanel { Spacing = 10 };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.Bold });
            foreach (Control c in items) sp.Children.Add(c);
            return new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18),
                Child = sp
            };
        }

        private static StackPanel Field(string label, Control input)
        {
            var sp = new StackPanel { Spacing = 4 };
            sp.Children.Add(new TextBlock { Text = label, FontSize = 13, Opacity = 0.7 });
            sp.Children.Add(input);
            return sp;
        }

        private static byte[] LoadEmbeddedIco()
        {
            try
            {
                using (Stream s = typeof(MainWindow).Assembly.GetManifestResourceStream("shubbak.ico"))
                {
                    if (s == null) return null;
                    using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
                }
            }
            catch { return null; }
        }

        private void ShowIcon(byte[] ico)
        {
            try
            {
                SkiaSharp.SKBitmap bmp = IcoTools.PreviewOf(ico);
                if (bmp != null)
                {
                    using (MemoryStream ms = new MemoryStream())
                    {
                        using (var img = SkiaSharp.SKImage.FromBitmap(bmp))
                        using (var data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                            ms.Write(data.ToArray(), 0, (int)data.Size);
                        ms.Position = 0;
                        iconPreview.Source = new Bitmap(ms);
                    }
                }
            }
            catch { }
        }

        private void RefreshKind()
        {
            bool link = linkRadio.IsChecked == true;
            urlBox.IsVisible = link;
            pathPanel.IsVisible = !link;
            dbPanel.IsVisible = phpRadio.IsChecked == true;
            pathBox.Watermark = staticRadio.IsChecked == true ? "مجلد فيه ملفات الموقع" : "مجلد مشروع PHP";
            scanLabel.Text = "";
        }

        private async Task PickFolder()
        {
            var res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, Title = "اختار مجلد المشروع" });
            if (res == null || res.Count == 0) return;
            string p = res[0].Path.LocalPath;
            pathBox.Text = p;
            await ScanFolder(p);
        }

        private Task ScanFolder(string p)
        {
            try
            {
                scan = SiteScanner.Scan(p);
                string s = scan.Summary();
                if (scan.SqlRel != null && scan.SqlRel.Length > 0) s += "  •  ملف SQL: " + Path.GetFileName(scan.SqlRel) + " (" + SiteScan.FmtSize(scan.SqlSize) + ")";
                scanLabel.Text = s;
                if (scan.IsPhp) phpRadio.IsChecked = true; else staticRadio.IsChecked = true;
                if (!string.IsNullOrEmpty(scan.DbName)) dbNameBox.Text = scan.DbName;
                if (!string.IsNullOrEmpty(scan.DbUser)) dbUserBox.Text = scan.DbUser;
                if (!string.IsNullOrEmpty(scan.DbPass)) dbPassBox.Text = scan.DbPass;
                if (string.IsNullOrEmpty(nameBox.Text)) nameBox.Text = new DirectoryInfo(p).Name;
                Log("تم فحص المجلد: " + s);
            }
            catch (Exception ex) { scanLabel.Text = "مقدرتش أقرا المجلد: " + ex.Message; }
            return Task.CompletedTask;
        }

        private async Task PickIcon()
        {
            var res = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = "اختار صورة الأيقونة",
                FileTypeFilter = new[] { new FilePickerFileType("صور") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.ico", "*.webp", "*.bmp" } } }
            });
            if (res == null || res.Count == 0) return;
            try
            {
                icoBytes = IcoTools.FromFile(res[0].Path.LocalPath);
                iconLabel.Text = Path.GetFileName(res[0].Path.LocalPath);
                ShowIcon(icoBytes);
                Log("الأيقونة: " + iconLabel.Text);
            }
            catch (Exception ex) { Status("مشكلة في الأيقونة: " + ex.Message, false); }
        }

        private void Log(string line)
        {
            Dispatcher.UIThread.Post(() =>
            {
                logBox.Text = (logBox.Text ?? "") + line + Environment.NewLine;
                logBox.CaretIndex = logBox.Text.Length;
            });
        }

        private void Status(string msg, bool ok)
        {
            Dispatcher.UIThread.Post(() =>
            {
                statusLabel.Text = msg;
                statusLabel.Foreground = new SolidColorBrush(Color.Parse(ok ? "#0A7A3D" : "#B3261E"));
            });
        }

        private void SetProgress(int pct, string txt)
        {
            Dispatcher.UIThread.Post(() =>
            {
                progress.IsVisible = true;
                progress.Value = pct;
                if (txt != null) statusLabel.Text = txt;
            });
        }

        private async Task StartBuild()
        {
            buildButton.IsEnabled = false;
            progress.IsVisible = true; progress.Value = 2;
            logBox.Text = "";
            try
            {
                string kind = linkRadio.IsChecked == true ? "link" : (phpRadio.IsChecked == true ? "php" : "static");
                string path = (pathBox.Text ?? "").Trim();
                string url = (urlBox.Text ?? "").Trim();
                if (kind == "link")
                {
                    if (url.Length == 0) { Status("اكتب رابط الموقع الأول.", false); return; }
                    if (!url.StartsWith("http://") && !url.StartsWith("https://")) url = "https://" + url;
                }
                else
                {
                    if (!Directory.Exists(path)) { Status("اختار مجلد صحيح.", false); return; }
                    if (scan == null) await ScanFolder(path);
                }
                string suggested = "";
                if (kind == "link") { try { suggested = new Uri(url).Host.Replace("www.", ""); } catch { suggested = "app"; } }
                else suggested = new DirectoryInfo(path).Name;
                string name = (nameBox.Text ?? "").Trim();
                if (name.Length == 0) name = suggested;
                string outPath = await AskSavePath(name + ".exe");
                if (outPath == null) { Status("اتلغى الحفظ.", false); return; }

                // Avalonia controls belong to the UI thread: every value has to be taken out of the
                // boxes BEFORE Task.Run. Reading a TextBox inside the background task threw
                // "Call from invalid thread" and killed every folder build.
                string credit = (creditBox.Text ?? "").Trim();
                string phone = (phoneBox.Text ?? "").Trim();
                string dbName = (dbNameBox.Text ?? "").Trim();
                string dbUser = (dbUserBox.Text ?? "").Trim();
                string dbPass = dbPassBox.Text ?? "";
                string scanDbName = scan != null ? (scan.DbName ?? "") : "";
                string scanDbUser = scan != null ? (scan.DbUser ?? "") : "";
                string scanDbPass = scan != null ? (scan.DbPass ?? "") : "";
                string scanSqlRel = scan != null ? (scan.SqlRel ?? "") : "";
                byte[] ico = icoBytes;
                string mode = kind;
                string p2 = path;

                await Task.Run(() =>
                {
                    if (kind == "link")
                    {
                        SetProgress(20, "بجهز ملف التشغيل...");
                        byte[] stub = Embedded("SiteApp.exe");
                        BuildCore.Generate(stub, url, phone, credit, ico, outPath, "logo", 3, "", null, new Uri(url).Host);
                        Log("اتعمل ملف التشغيل: " + Path.GetFileName(outPath));
                    }
                    else
                    {
                        SetProgress(10, "بجهز الملفات...");
                        BundleSpec spec = new BundleSpec();
                        spec.Kind = kind;
                        spec.WwwDir = p2;
                        spec.DbName = dbName.Length > 0 ? dbName : (scanDbName.Length > 0 ? scanDbName : "app");
                        spec.DbUser = dbUser.Length > 0 ? dbUser : (scanDbUser.Length > 0 ? scanDbUser : "root");
                        spec.DbPass = dbPass.Length > 0 ? dbPass : scanDbPass;
                        spec.RewriteConfig = kind == "php";
                        if (scanSqlRel.Length > 0) spec.SqlFile = Path.Combine(p2, scanSqlRel);
                        if (kind == "php")
                        {
                            spec.PhpDir = Runtimes.EnsurePhp("8.2.36", null, Log);
                            if (!string.IsNullOrEmpty(spec.SqlFile)) spec.MariaDir = Runtimes.EnsureMaria(null, Log);
                            spec.CaFile = Runtimes.EnsureCa(Log);
                        }
                        BundleBuilder.Progress = (done, total) =>
                        {
                            int pct = total > 0 ? (int)(10 + 80.0 * done / total) : 50;
                            SetProgress(pct, "بضغط الملفات: " + (done / 1048576) + " من " + (total / 1048576) + " ميجا");
                        };
                        byte[] stub = Embedded("BundleApp.exe");
                        BundleBuilder.Build(stub, spec, phone, credit, ico, outPath, "logo", 3, null, Log);
                        BundleBuilder.Progress = null;
                        foreach (string ch in spec.ConfigChanges) Log("  " + ch);
                        Log("اتعمل الملف: " + Path.GetFileName(outPath) + " (" + (new FileInfo(outPath).Length / 1048576) + " ميجا)");
                    }
                });
                lastOutput = outPath;
                SetProgress(100, "تم! الملف هنا: " + outPath);
                Status("تم! الملف هنا: " + outPath, true);
            }
            catch (Exception ex)
            {
                Status("حصلت مشكلة: " + ex.Message, false);
                Log("خطأ: " + ex);
            }
            finally { buildButton.IsEnabled = true; }
        }

        private static byte[] Embedded(string name)
        {
            using (Stream s = typeof(MainWindow).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) throw new IOException("الملف الداخلي مش موجود: " + name);
                using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
            }
        }

        private async Task<string> AskSavePath(string suggested)
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "احفظ البرنامج فين؟",
                SuggestedFileName = suggested,
                DefaultExtension = "exe",
                FileTypeChoices = new[] { new FilePickerFileType("برنامج ويندوز") { Patterns = new[] { "*.exe" } } }
            });
            if (file == null) return null;
            return file.Path.LocalPath;
        }
    }
}
