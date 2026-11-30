using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

internal static class V8Test
{
    static byte[] Ico(Color c)
    {
        using (Bitmap b = new Bitmap(256, 256, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Transparent); using (SolidBrush br = new SolidBrush(c)) g.FillEllipse(br, 8, 8, 240, 240); }
            return BuildCore.IcoFromImage(b);
        }
    }
    static void Main(string[] a)
    {
        Action<string> log = delegate (string m) { Console.WriteLine("  log: " + m); };
        string www = a[1], outPath = a[2];
        byte[] launcher = File.ReadAllBytes(a[0]);
        // 1) same path twice, different logo
        for (int i = 0; i < 2; i++)
        {
            BundleSpec s = new BundleSpec(); s.Kind = "static"; s.WwwDir = www;
            BundleBuilder.Build(launcher, s, "010", "test", Ico(i == 0 ? Color.Red : Color.Blue), outPath, "logo", 1, null, log);
            IconRefresh.AfterBuild(outPath);
            FileInfo fi = new FileInfo(outPath);
            Console.WriteLine("build " + (i + 1) + ": size=" + fi.Length + " created=" + fi.CreationTime.ToString("HH:mm:ss.fff") + " sha=" + Convert.ToBase64String(System.Security.Cryptography.SHA1.Create().ComputeHash(File.ReadAllBytes(outPath))).Substring(0, 8));
            System.Threading.Thread.Sleep(1500);
        }
        // 2) bug scenario: project folder typed in PHP box, and empty-engine path
        Console.WriteLine("FindPhpDir(project)=" + (Runtimes.FindPhpDir(www) ?? "null (-> error asks to fix field)"));
        Console.WriteLine("FindPhpDir(\"\")=" + (Runtimes.FindPhpDir("") ?? "null (-> auto download)"));
        if (a.Length > 3)
        {
            string php = Runtimes.EnsurePhp("8.3.37", "", log);
            Console.WriteLine("EnsurePhp(empty box) -> " + php + " php.exe=" + File.Exists(Path.Combine(php, "php.exe")));
            Console.WriteLine("FindPhpDir(parent of php)=" + Runtimes.FindPhpDir(Path.GetDirectoryName(php)));
        }
    }
}
