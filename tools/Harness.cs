using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Command-line harness: builds a real launcher exe through BuildCore so the
// generated start screen can be checked without clicking through the UI.
internal static class Harness
{
    private static void Main(string[] args)
    {
        try
        {
            string launcherPath = args.Length > 0 ? args[0] : "out/SiteApp.exe";
            string outPath = args.Length > 1 ? args[1] : "out/test-app.exe";
            string url = args.Length > 2 ? args[2] : "https://codeandpixel.com";
            string phone = args.Length > 3 ? args[3] : "01508090753";
            // The shell hands Arabic argv over in the console code page, so the real
            // text is compiled in and "default" selects it.
            string credit = (args.Length > 4 && args[4] != "default") ? args[4] : "برمجة وتطوير سامي أحمد";
            string mode = args.Length > 5 ? args[5] : "logo";
            int secs = args.Length > 6 ? int.Parse(args[6]) : 8;

            byte[] launcher = File.ReadAllBytes(launcherPath);
            byte[] ico;
            using (Bitmap logo = MakeLogo(512))
            {
                ico = BuildCore.IcoFromImage(logo);
            }
            BuildCore.Generate(launcher, url, phone, credit, ico, outPath, mode, secs, null, null);
            Console.WriteLine("built " + outPath + " (" + new FileInfo(outPath).Length + " bytes)");
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAILED: " + ex);
            Environment.Exit(1);
        }
    }

    private static Bitmap MakeLogo(int size)
    {
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, size, size),
                Color.FromArgb(41, 163, 255), Color.FromArgb(255, 106, 26), 45f))
            {
                g.FillEllipse(b, new Rectangle(8, 8, size - 16, size - 16));
            }
            using (SolidBrush w = new SolidBrush(Color.White))
            {
                g.FillRectangle(w, new Rectangle(size / 3, size / 3, size / 3, size / 3));
            }
        }
        return bmp;
    }
}
