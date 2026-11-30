using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// CLI: BundleHarness.exe <BundleApp.exe> <out.exe> <kind> <wwwDir> [phpDir] [mariaDir] [sqlFile] [dbName] [dbUser] [dbPass] [secs]
internal static class BundleHarness
{
    private static void Main(string[] a)
    {
        try
        {
            BundleSpec s = new BundleSpec();
            s.Kind = a[2]; s.WwwDir = a[3];
            if (a.Length > 4 && a[4] != "-") s.PhpDir = a[4];
            if (a.Length > 5 && a[5] != "-") s.MariaDir = a[5];
            if (a.Length > 6 && a[6] != "-") s.SqlFile = a[6];
            if (a.Length > 7) s.DbName = a[7];
            if (a.Length > 8) s.DbUser = a[8];
            if (a.Length > 9) s.DbPass = a[9];
            string xc = Environment.GetEnvironmentVariable("SHB_EXTRACFG"); if (!string.IsNullOrEmpty(xc)) s.ExtraCfg = xc.Replace("\\n", "\r\n") + "\r\n";
            int secs = a.Length > 10 ? int.Parse(a[10]) : 2;
            byte[] ico;
            using (Bitmap bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, 256, 256), Color.FromArgb(41, 163, 255), Color.FromArgb(255, 106, 26), 45f))
                { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(b, 8, 8, 240, 240); }
                ico = BuildCore.IcoFromImage(bmp);
            }
            BundleBuilder.Build(File.ReadAllBytes(a[0]), s, "01067765058", "برمجة وتطوير سامي أحمد", ico, a[1], "logo", secs, null, delegate (string m) { Console.WriteLine(m); });
            string sn = Environment.GetEnvironmentVariable("SHB_SETUP"); if (!string.IsNullOrEmpty(sn)) { SetupBuilder.Make(File.ReadAllBytes(Environment.GetEnvironmentVariable("SHB_STUB")), a[1], a[1].Replace(".exe", "-Setup.exe"), sn, s.Id, "1.0.0", "Samy", true, true, true, ico); Console.WriteLine("setup built"); }
            Console.WriteLine("built " + a[1] + " " + new FileInfo(a[1]).Length);
        }
        catch (Exception ex) { Console.WriteLine("FAILED: " + ex); Environment.Exit(1); }
    }
}
