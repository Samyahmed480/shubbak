using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

// Setup / uninstaller stub. The builder appends: [app exe][meta text][int32 metaLen][int64 exeLen]["SHBKSETUP1"].
// Run normally: installs. Run as uninstall.exe (or with /uninstall): removes. Test switches: /S silent, /keepdata or /deldata.
internal static class SetupProgram
{
    private const string Magic = "SHBKSETUP1";
    private static Dictionary<string, string> meta = new Dictionary<string, string>();
    private static byte[] exeBytes;
    private static string[] args;
    private static string Name { get { return M("name", "App"); } }
    private static string M(string k, string d) { string v; return meta.TryGetValue(k, out v) ? v : d; }
    private static bool Flag(string f) { foreach (string a in args) if (string.Equals(a, f, StringComparison.OrdinalIgnoreCase)) return true; return false; }
    private static string InstallDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Safe(Name));
    }
    private static string Safe(string n) { foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '-'); return n; }
    private static string RegKey { get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Shubbak_" + M("id", "app"); } }

    [STAThread]
    private static void Main(string[] a)
    {
        args = a;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string self = Process.GetCurrentProcess().MainModule.FileName;
        bool uninstall = Flag("/uninstall") || Path.GetFileName(self).StartsWith("uninstall", StringComparison.OrdinalIgnoreCase);
        try { ReadPayload(self); } catch (Exception ex) { MessageBox.Show("ملف التثبيت تالف: " + ex.Message); return; }
        if (uninstall) { Uninstall(self); return; }
        Install(self);
    }

    private static void ReadPayload(string self)
    {
        using (FileStream f = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            byte[] mg = Encoding.ASCII.GetBytes(Magic);
            f.Seek(-(mg.Length + 8 + 4), SeekOrigin.End);
            byte[] tail = new byte[12 + mg.Length]; f.Read(tail, 0, tail.Length);
            int metaLen = BitConverter.ToInt32(tail, 0); long exeLen = BitConverter.ToInt64(tail, 4);
            if (Encoding.ASCII.GetString(tail, 12, mg.Length) != Magic) throw new IOException("no payload");
            long end = f.Length - tail.Length;
            f.Seek(end - metaLen, SeekOrigin.Begin);
            byte[] mb = new byte[metaLen]; f.Read(mb, 0, metaLen);
            foreach (string line in Encoding.UTF8.GetString(mb).Split('\n'))
            { int eq = line.IndexOf('='); if (eq > 0) meta[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim(); }
            f.Seek(end - metaLen - exeLen, SeekOrigin.Begin);
            exeBytes = new byte[exeLen]; int got = 0; while (got < exeLen) { int n = f.Read(exeBytes, got, (int)Math.Min(1 << 20, exeLen - got)); if (n <= 0) break; got += n; }
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLinkCoClass { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl); void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey); void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd); void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID); [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, int dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName); void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    private static void MakeLink(string lnk, string target, string workDir)
    {
        try
        {
            IShellLinkW sl = (IShellLinkW)new ShellLinkCoClass();
            sl.SetPath(target); sl.SetWorkingDirectory(workDir); sl.SetIconLocation(target, 0);
            ((IPersistFile)sl).Save(lnk, true);
            if (File.Exists(lnk)) return;
        }
        catch (Exception ex) { Log("IShellLink failed: " + ex.Message); }
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            Type lt = l.GetType();
            lt.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, l, new object[] { target });
            lt.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, l, new object[] { workDir });
            lt.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, l, new object[] { target + ",0" });
            lt.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, l, null);
        }
        catch (Exception ex) { Log("shortcut failed " + lnk + ": " + ex.Message); }
    }

    private static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Safe(Name) + ".lnk"); } }
    private static string StartDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Safe(Name)); } }
    private static void Log(string s) { try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "shubbak-setup.log"), DateTime.Now.ToString("s") + " " + s + Environment.NewLine); } catch { } }

    private static void DoInstall(Action<int, string> prog)
    {
        string dir = InstallDir(); Directory.CreateDirectory(dir);
        string app = Path.Combine(dir, Safe(Name) + ".exe");
        prog(15, "بنفرد ملفات البرنامج...");
        File.WriteAllBytes(app, exeBytes);
        bool un = M("uninstaller", "1") == "1";
        string unExe = Path.Combine(dir, "uninstall.exe");
        if (un) { prog(45, "بنجهز برنامج الإزالة..."); File.Copy(Process.GetCurrentProcess().MainModule.FileName, unExe, true); }
        prog(65, "بنعمل الاختصارات...");
        if (M("desktop", "1") == "1") MakeLink(Desktop, app, dir);
        if (M("startmenu", "1") == "1") { Directory.CreateDirectory(StartDir); MakeLink(Path.Combine(StartDir, Safe(Name) + ".lnk"), app, dir); }
        prog(85, "بنسجّل البرنامج في ويندوز...");
        if (un)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                k.SetValue("DisplayName", Name); k.SetValue("DisplayVersion", M("version", "1.0.0"));
                k.SetValue("Publisher", "Code & Pixel"); k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", app); k.SetValue("UninstallString", "\"" + unExe + "\"");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
        prog(100, "تم التثبيت.");
        Log("installed to " + dir);
    }

    private static Form MakeForm(string title, out Label status, out ProgressBar bar)
    {
        Form f = new Form(); f.Text = title; f.ClientSize = new Size(460, 190); f.StartPosition = FormStartPosition.CenterScreen;
        f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.RightToLeft = RightToLeft.Yes; f.RightToLeftLayout = true;
        f.BackColor = Color.FromArgb(5, 14, 27); f.ForeColor = Color.FromArgb(242, 247, 255); f.Font = new Font("Segoe UI", 10f);
        Label t = new Label(); t.Text = title; t.Font = new Font("Segoe UI", 14f, FontStyle.Bold); t.SetBounds(20, 18, 420, 32); f.Controls.Add(t);
        status = new Label(); status.Text = "جاهز."; status.SetBounds(20, 66, 420, 26); status.ForeColor = Color.FromArgb(147, 169, 199); f.Controls.Add(status);
        bar = new ProgressBar(); bar.SetBounds(20, 100, 420, 18); f.Controls.Add(bar);
        Label c = new Label(); c.Text = "برمجة وتطوير " + M("credit", "Code & Pixel"); c.SetBounds(20, 150, 420, 24); c.ForeColor = Color.FromArgb(255, 106, 26); f.Controls.Add(c);
        return f;
    }

    private static void Install(string self)
    {
        if (Flag("/S")) { try { DoInstall(delegate (int p, string m) { }); } catch (Exception ex) { Log("install failed: " + ex); Environment.Exit(1); } return; }
        Label st; ProgressBar bar; Form f = MakeForm("تثبيت " + Name, out st, out bar);
        Button go = new Button(); go.Text = "تثبيت"; go.SetBounds(20, 128, 130, 34); go.FlatStyle = FlatStyle.Flat; go.BackColor = Color.FromArgb(41, 163, 255); go.ForeColor = Color.Black;
        f.Controls.Add(go);
        Button run = new Button(); run.Text = "شغّل البرنامج"; run.SetBounds(160, 128, 150, 34); run.FlatStyle = FlatStyle.Flat; run.Visible = false; run.ForeColor = Color.White;
        f.Controls.Add(run);
        st.Text = "هيتثبت في: " + InstallDir();
        go.Click += delegate
        {
            go.Enabled = false;
            try
            {
                DoInstall(delegate (int p, string m) { bar.Value = p; st.Text = m; Application.DoEvents(); });
                run.Visible = true; go.Visible = false;
            }
            catch (Exception ex) { st.Text = "فشل التثبيت: " + ex.Message; st.ForeColor = Color.FromArgb(255, 106, 90); Log("install failed: " + ex); }
        };
        run.Click += delegate { try { Process.Start(Path.Combine(InstallDir(), Safe(Name) + ".exe")); } catch { } f.Close(); };
        Application.Run(f);
    }

    private static void Uninstall(string self)
    {
        string dir = InstallDir();
        bool del;
        if (Flag("/deldata")) del = true;
        else if (Flag("/keepdata")) del = false;
        else
        {
            DialogResult r = MessageBox.Show("إزالة " + Name + "؟\n\nتمسح كمان بيانات البرنامج (قاعدة البيانات والملفات المحفوظة)؟\nنعم = امسح كل حاجة | لا = احتفظ بالبيانات", "إزالة " + Name,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            if (r == DialogResult.Cancel) return;
            del = r == DialogResult.Yes;
        }
        try { foreach (Process p in Process.GetProcessesByName(Safe(Name))) { try { p.Kill(); } catch { } } } catch { }
        try { if (File.Exists(Desktop)) File.Delete(Desktop); } catch { }
        try { if (Directory.Exists(StartDir)) Directory.Delete(StartDir, true); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(RegKey, false); } catch { }
        if (del)
        {
            try { string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shubbak", M("id", "app")); if (Directory.Exists(data)) Directory.Delete(data, true); } catch (Exception ex) { Log("data delete: " + ex.Message); }
        }
        try { File.Delete(Path.Combine(dir, Safe(Name) + ".exe")); } catch { }
        // uninstall.exe is running: remove the folder after we exit.
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + dir + "\"");
            psi.CreateNoWindow = true; psi.UseShellExecute = false; Process.Start(psi);
        }
        catch { }
        if (!Flag("/S")) MessageBox.Show(del ? "تمت الإزالة مع البيانات." : "تمت الإزالة. بيانات البرنامج محفوظة.", "إزالة " + Name);
        Log("uninstalled deldata=" + del);
    }
}
