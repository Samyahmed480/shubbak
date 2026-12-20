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
        // ---------- pickers ----------

        async Task PickFolder(TextBox target)
        {
            IReadOnlyList<IStorageFolder> res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                AllowMultiple = false,
                Title = "اختار مجلد"
            });
            if (res == null || res.Count == 0) return;
            string p = res[0].Path.LocalPath;
            target.Text = p;
            if (ReferenceEquals(target, folderBox)) await ScanFolder(p);
        }

        async Task PickSql()
        {
            IReadOnlyList<IStorageFile> res = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = "اختار ملف قاعدة البيانات",
                FileTypeFilter = new[] { new FilePickerFileType("SQL") { Patterns = new[] { "*.sql" } } }
            });
            if (res == null || res.Count == 0) return;
            sqlBox.Text = res[0].Path.LocalPath;
        }

        async Task PickIcon()
        {
            IReadOnlyList<IStorageFile> res = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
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
                iconPreview.Source = IconBitmap(icoBytes);
                if (logoFile != null) { logoFile.Selected = true; logoBuiltIn.Selected = false; }
                Log("الأيقونة: " + iconLabel.Text);
            }
            catch (Exception ex) { Status("مشكلة في الأيقونة: " + ex.Message, false); }
        }

        Task ScanFolder(string p)
        {
            try
            {
                scan = SiteScanner.Scan(p);
                string s = scan.Summary();
                if (scan.SqlRel != null && scan.SqlRel.Length > 0)
                    s += "  •  ملف SQL: " + Path.GetFileName(scan.SqlRel) + " (" + SiteScan.FmtSize(scan.SqlSize) + ")";
                scanLabel.Text = s;
                if (scan.IsPhp) SetKind(Kind.Php); else SetKind(Kind.Static);
                if (!string.IsNullOrEmpty(scan.DbName)) dbNameBox.Text = scan.DbName;
                if (!string.IsNullOrEmpty(scan.DbUser)) dbUserBox.Text = scan.DbUser;
                if (!string.IsNullOrEmpty(scan.DbPass)) dbPassBox.Text = scan.DbPass;
                if (!string.IsNullOrEmpty(scan.SqlRel)) sqlBox.Text = Path.Combine(p, scan.SqlRel);
                if (string.IsNullOrEmpty(nameBox.Text)) nameBox.Text = new DirectoryInfo(p).Name;
                Log("تم فحص المجلد: " + s);
            }
            catch (Exception ex) { scanLabel.Text = "مقدرتش أقرا المجلد: " + ex.Message; }
            return Task.CompletedTask;
        }

        // ---------- icons ----------

        static byte[] LoadEmbeddedIco()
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

        static Bitmap IconBitmap(byte[] ico) { return IconBitmap(ico, 256); }

        // Draws the icon from the frame that fits the on-screen size, so a 16px
        // title-bar icon comes from the 16px frame and the 40px sidebar logo from
        // the 48px one instead of a 256px downscale.
        static Bitmap IconBitmap(byte[] ico, int size)
        {
            try
            {
                SkiaSharp.SKBitmap bmp = IcoTools.PreviewOf(ico, size);
                if (bmp == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (SkiaSharp.SKImage img = SkiaSharp.SKImage.FromBitmap(bmp))
                    using (SkiaSharp.SKData data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                        ms.Write(data.ToArray(), 0, (int)data.Size);
                    ms.Position = 0;
                    return new Bitmap(ms);
                }
            }
            catch { return null; }
        }

        // ---------- status helpers ----------

        void Log(string line)
        {
            Dispatcher.UIThread.Post(() =>
            {
                logBox.Text = (logBox.Text ?? "") + line + Environment.NewLine;
                logBox.CaretIndex = logBox.Text.Length;
            });
        }

        void Status(string msg, bool ok)
        {
            Dispatcher.UIThread.Post(() =>
            {
                statusLabel.Text = msg;
                statusLabel.Foreground = ok ? GreenBrush : RedBrush;
            });
        }

        void SetProgress(int pct, string txt)
        {
            Dispatcher.UIThread.Post(() =>
            {
                progress.IsVisible = true;
                progress.Value = pct;
                if (txt != null) statusLabel.Text = txt;
            });
        }

        // ---------- about ----------

        void ShowAbout()
        {
            Window w = new Window
            {
                Title = "عن شبّاك",
                Width = 460,
                Height = 260,
                Background = Br(Palette.Bg),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = UiFont
            };
            StackPanel body = new StackPanel { Spacing = 10, Margin = new Thickness(24) };
            body.Children.Add(Txt(Copy.AppName + " v" + AppVersion, 18, TextBrush, true));
            body.Children.Add(Txt("نسخة أوبونتو من شبّاك — نفس تصميم نسخة ويندوز ونفس الخطوات.", 11, MutedBrush));
            body.Children.Add(Txt("بتطلّع ملف EXE ويندوز واحد من رابط موقع، أو مجلد HTML، أو مشروع PHP + MySQL.", 11, MutedBrush));
            body.Children.Add(Txt("github.com/Samyahmed480/shubbak", 11, BlueBrush));
            Button close = MakeButton("تمام");
            close.HorizontalAlignment = HorizontalAlignment.Left;
            close.Click += (s, e) => w.Close();
            body.Children.Add(close);
            w.Content = body;
            w.ShowDialog(this);
        }

        // ---------- build ----------

        async Task<string> AskSavePath(string suggested)
        {
            IStorageFile file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "احفظ البرنامج فين؟",
                SuggestedFileName = suggested,
                DefaultExtension = "exe",
                FileTypeChoices = new[] { new FilePickerFileType("برنامج ويندوز") { Patterns = new[] { "*.exe" } } }
            });
            if (file == null) return null;
            return file.Path.LocalPath;
        }

        static byte[] Embedded(string name)
        {
            using (Stream s = typeof(MainWindow).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) throw new IOException("الملف الداخلي مش موجود: " + name);
                using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
            }
        }

        async Task StartBuild()
        {
            buildButton.IsEnabled = false;
            progress.IsVisible = true;
            progress.Value = 2;
            logBox.Text = "";
            try
            {
                string kindName = kind == Kind.Link ? "link" : (kind == Kind.Php ? "php" : "static");
                string path = (folderBox.Text ?? "").Trim();
                string url = NormalizeUrl((urlBox.Text ?? "").Trim());
                if (kind == Kind.Link)
                {
                    if ((urlBox.Text ?? "").Trim().Length == 0) { Status("اكتب رابط الموقع الأول.", false); return; }
                }
                else
                {
                    if (!Directory.Exists(path)) { Status("اختار مجلد صحيح.", false); return; }
                    if (scan == null) await ScanFolder(path);
                }

                string name = (nameBox.Text ?? "").Trim();
                if (name.Length == 0) name = SuggestedName();
                string outPath = await AskSavePath(name + ".exe");
                if (outPath == null) { Status("اتلغى الحفظ.", false); return; }

                // Avalonia controls belong to the UI thread: take every value out of the
                // boxes BEFORE Task.Run, or reading them in the background throws.
                string credit = (creditBox.Text ?? "").Trim();
                string phone = (phoneBox.Text ?? "").Trim();
                string dbName = (dbNameBox.Text ?? "").Trim();
                string dbUser = (dbUserBox.Text ?? "").Trim();
                string dbPass = dbPassBox.Text ?? "";
                string phpDir = (phpDirBox.Text ?? "").Trim();
                string mariaDir = (mariaDirBox.Text ?? "").Trim();
                string sqlPath = (sqlBox.Text ?? "").Trim();
                string scanDbName = scan != null ? (scan.DbName ?? "") : "";
                string scanDbUser = scan != null ? (scan.DbUser ?? "") : "";
                string scanDbPass = scan != null ? (scan.DbPass ?? "") : "";
                string scanSqlRel = scan != null ? (scan.SqlRel ?? "") : "";
                byte[] ico = icoBytes;
                string p2 = path;
                string extraCfg = BuildExtraCfg();

                await Task.Run(() =>
                {
                    if (kindName == "link")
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
                        spec.Kind = kindName;
                        spec.WwwDir = p2;
                        // Licence + server mode, exactly the keys the Windows builder writes.
                        spec.ExtraCfg = extraCfg;
                        spec.ExpiredHtmlPath = pendingExpiredHtml;
                        spec.DbName = dbName.Length > 0 ? dbName : (scanDbName.Length > 0 ? scanDbName : "app");
                        spec.DbUser = dbUser.Length > 0 ? dbUser : (scanDbUser.Length > 0 ? scanDbUser : "root");
                        spec.DbPass = dbPass.Length > 0 ? dbPass : scanDbPass;
                        spec.RewriteConfig = kindName == "php";
                        if (sqlPath.Length > 0) spec.SqlFile = sqlPath;
                        else if (scanSqlRel.Length > 0) spec.SqlFile = Path.Combine(p2, scanSqlRel);
                        if (kindName == "php")
                        {
                            spec.PhpDir = Runtimes.EnsurePhp("8.2.36", phpDir, Log);
                            if (!string.IsNullOrEmpty(spec.SqlFile)) spec.MariaDir = Runtimes.EnsureMaria(mariaDir, Log);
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
    }
}
