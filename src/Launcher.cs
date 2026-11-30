using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Shubbak launcher v4: opens the embedded website in its own window and shows
// the start screen (logo, custom image, or an intro site first).
//
// The builder patches the reserved text blobs below and may attach a splash
// image as an RCDATA resource (id 40000).
internal static class LauncherProgram
{
    // The 512 spaces after the marker are reserved bytes; the builder writes the URL here.
    private static readonly string UrlBlob = "__URL_BEGIN__                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                ";
    // The 128 spaces after the marker are reserved bytes; the builder writes the credit phone here.
    private static readonly string PhoneBlob = "__PHONE_BEGIN__                                                                                                                                ";
    // The 128 spaces after the marker are reserved bytes; the builder writes the credit name here.
    private static readonly string CreditBlob = "__CREDIT_BEGIN__                                                                                                                                ";
    // Start screen mode: "logo", "imag" or "site".
    private static readonly string ModeBlob = "__MODE_BEGIN__        ";
    // How long the start screen stays up, in seconds.
    private static readonly string SecsBlob = "__SECS_BEGIN__    ";
    // Optional site that opens before the main one.
    private static readonly string IntroBlob = "__INTRO_BEGIN__                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                ";

    internal static string PhoneB { get { return PhoneBlob; } }
    internal static string CreditB { get { return CreditBlob; } }
    internal static string ModeB { get { return ModeBlob; } }
    internal static string SecsB { get { return SecsBlob; } }

    private const int SplashImageId = 40000;
    private const int RT_RCDATA = 10;

    [STAThread]
    private static void Main()
    {
        string url = Blob(UrlBlob, "__URL_BEGIN__");
        Log("url=[" + url + "]");
        if (url.Length == 0) return;
        url = url.Replace("\"", "");
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            url = "https://" + url;
        }

        string mode = Blob(ModeBlob, "__MODE_BEGIN__").ToLowerInvariant();
        string intro = Blob(IntroBlob, "__INTRO_BEGIN__");
        int seconds = ParseSeconds(Blob(SecsBlob, "__SECS_BEGIN__"));

        Log("mode=" + mode + " secs=" + seconds + " credit=[" + Blob(CreditBlob, "__CREDIT_BEGIN__") + "]");
        if (mode == "site" && intro.Length > 0)
        {
            Launch(intro);
        }
        else
        {
            Launch(url);
        }

        if (seconds > 0)
        {
            try { ShowSplash(mode, seconds, url, intro); }
            catch (Exception ex) { LogError(ex); }
        }
        else if (mode == "site" && intro.Length > 0)
        {
            Launch(url);
        }
    }

    // Diagnostics only: a start-screen failure must never stop the app, but it is
    // useful to leave a note of what went wrong next to the exe.
    private static void Log(string text)
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath) ?? ".", "shubbak-splash-error.txt");
            File.AppendAllText(path, DateTime.Now.ToString("s") + " " + text + Environment.NewLine);
        }
        catch { }
    }

    private static void LogError(Exception ex)
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath) ?? ".", "shubbak-splash-error.txt");
            File.AppendAllText(path, DateTime.Now.ToString("s") + " " + ex + Environment.NewLine);
        }
        catch { }
    }

    internal static string Blob(string blob, string marker)
    {
        if (blob == null || blob.Length <= marker.Length) return "";
        string body = blob.Substring(marker.Length);
        int nul = body.IndexOf('\0');
        if (nul >= 0) body = body.Substring(0, nul);
        return body.Trim();
    }

    internal static int ParseSeconds(string text)
    {
        int value;
        if (!int.TryParse(text, out value)) return 3;
        if (value < 0) return 0;
        if (value > 30) return 30;
        return value;
    }

    private static void ShowSplash(string mode, int seconds, string url, string intro)
    {
        using (StartScreen screen = new StartScreen(mode, seconds, Blob(PhoneBlob, "__PHONE_BEGIN__"), Blob(CreditBlob, "__CREDIT_BEGIN__")))
        {
            screen.ShowDialog();
        }
        if (mode == "site" && intro.Length > 0) Launch(url);
    }

    private static bool Launch(string url)
    {
        if (string.IsNullOrEmpty(url)) return false;
        bool launched = false;
        foreach (Candidate c in BuildCandidates())
        {
            try
            {
                if (!File.Exists(c.Path)) continue;
                string args = c.AppMode ? "--app=\"" + url + "\"" : "-new-window \"" + url + "\"";
                Process.Start(c.Path, args);
                launched = true;
                break;
            }
            catch { /* try the next browser */ }
        }

        if (!launched)
        {
            // No known browser found: ask Windows for the default browser.
            try { Process.Start(url); launched = true; } catch { }
            if (!launched) { try { Process.Start("rundll32.exe", "url.dll,FileProtocolHandler " + url); launched = true; } catch { } }
            if (!launched) { try { Process.Start("cmd.exe", "/c start \"\" \"" + url + "\""); launched = true; } catch { } }
        }
        return launched;
    }

    internal sealed class Candidate
    {
        public string Path;
        public bool AppMode; // chromium --app vs plain url argument
        public Candidate(string path, bool appMode) { Path = path; AppMode = appMode; }
    }

    internal static IEnumerable<Candidate> BuildCandidates()
    {
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pfx = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        string[][] chromium =
        {
            new[] { "Microsoft", "Edge", "Application", "msedge.exe" },
            new[] { "Google", "Chrome", "Application", "chrome.exe" },
            new[] { "BraveSoftware", "Brave-Browser", "Application", "brave.exe" },
            new[] { "Vivaldi", "Application", "vivaldi.exe" },
            new[] { "Programs", "Opera", "opera.exe" },
            new[] { "Programs", "Opera GX", "opera.exe" },
            new[] { "Chromium", "Application", "chrome.exe" },
        };
        string[] roots = { pf, pfx, lad };
        foreach (string[] rel in chromium)
        {
            foreach (string root in roots)
            {
                string[] parts = new string[rel.Length + 1];
                parts[0] = root;
                Array.Copy(rel, 0, parts, 1, rel.Length);
                yield return new Candidate(Path.Combine(parts), true);
            }
        }

        foreach (string root in roots)
        {
            yield return new Candidate(Path.Combine(root, "Mozilla Firefox", "firefox.exe"), false);
        }

        string[][] appPaths =
        {
            new[] { "msedge.exe", "app" },
            new[] { "chrome.exe", "app" },
            new[] { "brave.exe", "app" },
            new[] { "vivaldi.exe", "app" },
            new[] { "opera.exe", "app" },
            new[] { "firefox.exe", "win" },
        };
        foreach (string[] ap in appPaths)
        {
            string found = ReadAppPath(ap[0]);
            if (found != null) yield return new Candidate(found, ap[1] == "app");
        }
    }

    private static string ReadAppPath(string exeName)
    {
        string[] hives =
        {
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName,
            @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName,
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\" + exeName,
        };
        foreach (string key in hives)
        {
            try
            {
                object v = Registry.GetValue(key, "", null);
                string s = v as string;
                if (!string.IsNullOrEmpty(s) && File.Exists(s)) return s;
            }
            catch { }
        }
        return null;
    }

    // ---- embedded splash image (RCDATA 40000) ----

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindResource(IntPtr hModule, IntPtr lpName, IntPtr lpType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LoadResource(IntPtr hModule, IntPtr hResInfo);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LockResource(IntPtr hResData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint SizeofResource(IntPtr hModule, IntPtr hResInfo);

    internal static Bitmap LoadSplashImage()
    {
        try
        {
            IntPtr info = FindResource(IntPtr.Zero, (IntPtr)SplashImageId, (IntPtr)RT_RCDATA);
            if (info == IntPtr.Zero) return null;
            uint size = SizeofResource(IntPtr.Zero, info);
            if (size == 0 || size > 32 * 1024 * 1024) return null;
            IntPtr data = LoadResource(IntPtr.Zero, info);
            if (data == IntPtr.Zero) return null;
            IntPtr locked = LockResource(data);
            if (locked == IntPtr.Zero) return null;
            byte[] bytes = new byte[size];
            System.Runtime.InteropServices.Marshal.Copy(locked, bytes, 0, (int)size);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (Image img = Image.FromStream(ms, true, true))
            {
                Bitmap copy = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(img, new Rectangle(0, 0, copy.Width, copy.Height));
                }
                return copy;
            }
        }
        catch
        {
            return null;
        }
    }

    // ---- the start screen ----

    internal sealed class StartScreen : Form
    {
        // Code & Pixel palette
        private static readonly Color Brand = Color.FromArgb(41, 163, 255);
        private static readonly Color NavyTop = Color.FromArgb(9, 26, 47);
        private static readonly Color NavyBottom = Color.FromArgb(4, 12, 24);
        private static readonly Color Orange = Color.FromArgb(255, 106, 26);
        private static readonly Color CreditColor = Color.FromArgb(242, 247, 255);
        private static readonly Color PhoneColor = Color.FromArgb(122, 200, 255);
        private const string DefaultCredit = "برمجة وتطوير سامي أحمد";

        private readonly Timer closer;
        private readonly string mode;
        private readonly string phone;
        private readonly string credit;
        private readonly Bitmap picture;
        private readonly Bitmap icon;

        public StartScreen(string mode, int seconds, string phone, string credit)
        {
            this.mode = mode ?? "logo";
            this.phone = phone ?? "";
            this.credit = string.IsNullOrEmpty(credit) ? DefaultCredit : credit;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = NavyBottom;
            TopMost = true;
            ShowInTaskbar = false;
            RightToLeft = RightToLeft.Yes;
            // No RightToLeftLayout: it mirrors the whole client area (GDI), which flipped the
            // phone number and the top stripe. Text shaping stays right-to-left via the flag above.
            RightToLeftLayout = false;
            DoubleBuffered = true;

            if (this.mode == "imag")
            {
                picture = LoadSplashImage();
            }
            if (picture != null)
            {
                double ratio = (double)picture.Width / Math.Max(1, picture.Height);
                int w = 520;
                int h = (int)Math.Round(w / ratio);
                if (h > 420) { h = 420; w = (int)Math.Round(h * ratio); }
                if (h < 220) { h = 220; w = (int)Math.Round(h * ratio); }
                if (w < 300) { w = 300; }
                ClientSize = new Size(w, h);
            }
            else
            {
                ClientSize = new Size(420, 300);
            }

            try
            {
                Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null)
                {
                    using (Bitmap b = appIcon.ToBitmap())
                    {
                        icon = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(icon))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.DrawImage(b, new Rectangle(0, 0, icon.Width, icon.Height));
                        }
                    }
                }
            }
            catch { }

            closer = new Timer();
            closer.Interval = Math.Max(1, seconds) * 1000;
            closer.Tick += delegate { Close(); };
            closer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (picture != null)
                {
                    // fill the whole window with the picture, cropping the overflow
                    double scale = Math.Max((double)Width / picture.Width, (double)Height / picture.Height);
                    int w = Math.Max(1, (int)Math.Round(picture.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(picture.Height * scale));
                    g.DrawImage(picture, (Width - w) / 2, (Height - h) / 2, w, h);

                    // readable strip at the bottom
                    int strip = Math.Min(Height, 96);
                    using (LinearGradientBrush shade = new LinearGradientBrush(
                        new Rectangle(0, Height - strip, Width, strip),
                        Color.FromArgb(0, 0, 0, 0), Color.FromArgb(190, 0, 0, 0), LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(shade, 0, Height - strip, Width, strip);
                    }
                    DrawCredit(g, Color.White, PhoneColor, Height - strip + 22, true);
                }
                else
                {
                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), NavyTop, NavyBottom, LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(bg, 0, 0, Width, Height);
                    }
                    using (LinearGradientBrush stripe = new LinearGradientBrush(
                        new Rectangle(0, 0, Math.Max(1, Width), 6), Brand, Orange, LinearGradientMode.Horizontal))
                    {
                        g.FillRectangle(stripe, 0, 0, Width, 6);
                    }

                    int iconSize = 108;
                    Rectangle target = new Rectangle((Width - iconSize) / 2, 42, iconSize, iconSize);
                    if (icon != null)
                    {
                        g.DrawImage(icon, target);
                    }
                    else
                    {
                        using (SolidBrush box = new SolidBrush(Brand))
                        {
                            g.FillRectangle(box, target);
                        }
                    }

                    DrawCredit(g, CreditColor, PhoneColor, 168, false);
                }
            }
            catch
            {
                try { g.Clear(NavyBottom); } catch { }
            }
            base.OnPaint(e);
        }

        private void DrawCredit(Graphics g, Color creditColor, Color phoneColor, int top, bool centered)
        {
            using (Font creditFont = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (Font phoneFont = new Font("Segoe UI", 10.5f))
            {
                // TextRenderer (GDI) shapes Arabic properly and finds a fallback font;
                // GDI+ would draw empty boxes when the chosen font has no Arabic glyphs.
                TextFormatFlags flags = TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
                Rectangle creditRect = new Rectangle(4, top, Math.Max(10, Width - 8), 26);
                TextRenderer.DrawText(g, credit, creditFont, creditRect, creditColor, flags);

                if (!string.IsNullOrEmpty(phone))
                {
                    Rectangle phoneRect = new Rectangle(4, top + 28, Math.Max(10, Width - 8), 22);
                    // Drawn one digit at a time, left to right: inside this right-to-left
                    // window the text engine reverses a number run, and a phone number that
                    // reads backwards is worse than a plain loop.
                    DrawDigits(g, phone, phoneFont, phoneRect, phoneColor);
                }
            }
        }

        private static void DrawDigits(Graphics g, string text, Font font, Rectangle box, Color color)
        {
            try
            {
                float total = 0f;
                for (int i = 0; i < text.Length; i++) total += g.MeasureString(text.Substring(i, 1), font).Width;
                float x = box.X + Math.Max(0f, (box.Width - total) / 2f);
                float y = box.Y + Math.Max(0f, (box.Height - font.GetHeight(g)) / 2f);
                using (SolidBrush brush = new SolidBrush(color))
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        string ch = text.Substring(i, 1);
                        g.DrawString(ch, font, brush, x, y);
                        x += g.MeasureString(ch, font).Width;
                    }
                }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (closer != null) closer.Dispose();
                if (picture != null) picture.Dispose();
                if (icon != null) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
