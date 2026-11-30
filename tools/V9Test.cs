using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Test harness (not shipped): exercises the auto-detect scanner, the version
// resource, and the WM_DROPFILES drop path on a real window.
internal static class TestProgram
{
    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [STAThread]
    private static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "drop";

        if (mode == "scan")
        {
            SiteScan s = SiteScanner.Scan(args[1]);
            Console.WriteLine("php=" + s.IsPhp + " entry=" + s.Entry + " framework=" + s.Framework);
            Console.WriteLine("config=" + s.ConfigRel + " hasDb=" + s.HasDb + " db=" + s.DbName +
                              " user=" + s.DbUser + " pass=" + (s.DbPass.Length > 0 ? "(set)" : "(empty)"));
            Console.WriteLine("sql=" + s.SqlRel);
            Console.WriteLine("summary=" + s.Summary());
            return 0;
        }

        if (mode == "version")
        {
            byte[] launcher = File.ReadAllBytes(args[1]);
            byte[] ico = File.ReadAllBytes(args[2]);
            string outPath = args[3];
            BuildCore.Generate(launcher, "https://example.com", "01067765058", "برمجة وتطوير سامي أحمد",
                ico, outPath, "logo", 3, "", null, "Shop Demo");
            Console.WriteLine("built " + outPath + " (" + new FileInfo(outPath).Length + " bytes) version-report: " + VersionRes.LastReport);
            return 0;
        }

        // drop: open the builder on the project page and post a real WM_DROPFILES
        string target = args.Length > 1 ? args[1] : @"C:\site";
        Program.StartKind = 2;
        Program.StartSection = 1;
        Application.EnableVisualStyles();
        BuilderForm f = new BuilderForm();
        Timer t = new Timer();
        t.Interval = 4000;
        t.Tick += delegate(object s, EventArgs e)
        {
            t.Stop();
            try
            {
                bool ok = Post(f, target);
                Console.WriteLine("posted WM_DROPFILES " + target + " ok=" + ok + " err=" + Marshal.GetLastWin32Error() + " log=" + DropKit.LogPath);
            }
            catch (Exception ex) { Console.WriteLine("post failed: " + ex.Message); }
        };
        f.Shown += delegate { t.Start(); };
        Application.Run(f);
        return 0;
    }

    private static bool Post(Form f, string path)
    {
        byte[] name = Encoding.Unicode.GetBytes(path + "\0\0");
        byte[] data = new byte[20 + name.Length];
        BitConverter.GetBytes(20).CopyTo(data, 0);   // pFiles
        BitConverter.GetBytes(1).CopyTo(data, 16);   // fWide
        name.CopyTo(data, 20);

        IntPtr h = GlobalAlloc(0x0042, (UIntPtr)data.Length);   // GHND
        IntPtr p = GlobalLock(h);
        Marshal.Copy(data, 0, p, data.Length);
        GlobalUnlock(h);
        return PostMessage(f.Handle, 0x0233, h, IntPtr.Zero);
    }
}
