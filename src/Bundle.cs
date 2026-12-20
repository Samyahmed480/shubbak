using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Shubbak bundle launcher: the exe carries a zip (site files, optional PHP and MariaDB)
// after its own PE image. On start it unpacks once, starts what the site needs hidden,
// opens the site in an app window and stops everything when the window closes.
internal static partial class BundleProgram
{
    private const string Magic = "SHBKPAY1";
    private static Dictionary<string, string> cfg = new Dictionary<string, string>();
    private static string root, appDir, logPath;
    private static int webPort, dbPort;
    private static Process phpProc, dbProc;
    private static string bundleExe;
    private static long bundleOff, bundleLen;
    private static string dbServer, dbBin, dbArgs;
    private static TcpListener staticListener;
    private static string docRoot;
    private static volatile bool prepDone;
    private static string prepError;
    private static IntPtr job = IntPtr.Zero;
    private static string status = "جاري التحضير...";
    private static volatile bool stopping;
    private static int phpRestarts;
    private static string phpExeFile, phpArgLine, phpWorkDir;
    private static TcpListener errListener;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SuppressSystemErrorBoxes();
        try
        {
            string exe = Application.ExecutablePath;
            long off, len;
            if (!ReadTrailer(exe, out off, out len))
            {
                MessageBox.Show("الملف ناقص أو اتبدّل. ابنيه تاني من شبّاك.", "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            using (FileStream fs = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SubStream sub = new SubStream(fs, off, len))
            using (ZipArchive zip = new ZipArchive(sub, ZipArchiveMode.Read))
            {
                ZipArchiveEntry c = zip.GetEntry("shubbak.cfg");
                if (c == null) throw new IOException("إعدادات البرنامج مش موجودة.");
                using (StreamReader r = new StreamReader(c.Open(), Encoding.UTF8))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0) cfg[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
            }
            string id = Cfg("id", "app");
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shubbak", id);
            Directory.CreateDirectory(root);
            appDir = Path.Combine(root, "app");
            logPath = Path.Combine(root, "launcher.log");
            Log("start id=" + id + " kind=" + Cfg("kind", "static"));

            bool created;
            Mutex mutex = new Mutex(true, "Shubbak_" + id, out created);
            if (!created)
            {
                try
                {
                    string pf = Path.Combine(root, "port.txt");
                    if (File.Exists(pf))
                    {
                        int oldPort;
                        if (int.TryParse(File.ReadAllText(pf).Trim(), out oldPort) && WaitPort(oldPort, null, 3)) OpenOnly("http://127.0.0.1:" + oldPort + "/");
                        else Log("second instance: recorded port is not answering");
                    }
                }
                catch (Exception ex) { Log("second instance: " + ex.Message); }
                return;
            }

            bundleExe = exe; bundleOff = off; bundleLen = len;
            StartLicenseWatch();
            if (!LicenseOk())
            {
                // Locked: nothing of the app may stay runnable on this machine, and the
                // process ends when the customer closes the screen - no window left in the
                // background and nothing waiting.
                LockDown();
                Environment.Exit(0);
                return;
            }
            try { StartBackupScheduler(); } catch (Exception ex) { Log("backup start: " + ex.Message); }
            bool lanServer = false;
            try { if (LanOn()) lanServer = LanChooseMode(); } catch (Exception ex) { Log("lan mode: " + ex.Message); }
            MakeJob();
            string mode = LauncherProgram.Blob(PhoneModeBlob(), "__MODE_BEGIN__");
            Thread worker = new Thread(delegate () { Prepare(exe, off, len); });
            worker.IsBackground = true;
            worker.Start();

            int secs = LauncherProgram.ParseSeconds(LauncherProgram.Blob(SecsBlobValue(), "__SECS_BEGIN__"));
            if (secs > 0)
            {
                try
                {
                    using (LauncherProgram.StartScreen s = new LauncherProgram.StartScreen(mode.ToLowerInvariant(), secs,
                        LauncherProgram.Blob(PhoneBlobValue(), "__PHONE_BEGIN__"), LauncherProgram.Blob(CreditBlobValue(), "__CREDIT_BEGIN__")))
                    {
                        s.ShowDialog();
                    }
                }
                catch (Exception ex) { Log("splash: " + ex.Message); }
            }
            if (!prepDone) ShowBusy();
            if (prepError != null)
            {
                Log("ERROR " + prepError);
                MessageBox.Show(prepError + "\n\nتفاصيل أكتر في: " + logPath, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Error,
                    MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                Shutdown();
                return;
            }
            if (lanServer) { try { if (StartLan(webPort)) LanAnnounce(); } catch (Exception ex) { Log("lan start failed: " + ex.Message); } }
            File.WriteAllText(Path.Combine(root, "port.txt"), webPort.ToString());
            RunWindow("http://127.0.0.1:" + webPort + "/");
            Shutdown();
            GC.KeepAlive(mutex);
        }
        catch (Exception ex)
        {
            Log("FATAL " + ex);
            try { MessageBox.Show("حصلت مشكلة: " + ex.Message, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
            Shutdown();
        }
    }

    // Reserved blobs patched by the builder (same markers as the plain launcher).
    private static string PhoneBlobValue() { return LauncherProgram.PhoneB; }
    private static string CreditBlobValue() { return LauncherProgram.CreditB; }
    private static string PhoneModeBlob() { return LauncherProgram.ModeB; }
    private static string SecsBlobValue() { return LauncherProgram.SecsB; }

    private static string Cfg(string k, string d) { string v; return cfg.TryGetValue(k, out v) && v.Length > 0 ? v : d; }

    private static void Log(string t)
    {
        try { if (logPath != null) File.AppendAllText(logPath, DateTime.Now.ToString("s") + " " + t + Environment.NewLine); } catch { }
    }

    private static bool ReadTrailer(string exe, out long off, out long len)
    {
        off = 0; len = 0;
        using (FileStream fs = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            if (fs.Length < 16) return false;
            fs.Seek(-16, SeekOrigin.End);
            byte[] t = new byte[16];
            int n = 0;
            while (n < 16) { int r = fs.Read(t, n, 16 - n); if (r <= 0) return false; n += r; }
            if (Encoding.ASCII.GetString(t, 8, 8) != Magic) return false;
            len = BitConverter.ToInt64(t, 0);
            off = fs.Length - 16 - len;
            return len > 0 && off > 0;
        }
    }

    // ---------------- preparation (runs on a worker thread) ----------------

    private static void Prepare(string exe, long off, long len)
    {
        try
        {
            EnsureExtracted(exe, off, len);

            docRoot = Path.Combine(appDir, "www");
            string kind = Cfg("kind", "static");
            if (kind == "php")
            {
                if (!File.Exists(Path.Combine(docRoot, "index.php")) && !File.Exists(Path.Combine(docRoot, "index.html")) &&
                    File.Exists(Path.Combine(docRoot, "public", "index.php")))
                    docRoot = Path.Combine(docRoot, "public");
                webPort = FreePort();
                if (Cfg("db", "none") == "maria") StartDatabase();
                StartPhp();
            }
            else
            {
                webPort = FreePort();
                staticListener = new TcpListener(IPAddress.Loopback, webPort);
                staticListener.Start(64);
                Thread t = new Thread(delegate () { StaticLoop(staticListener, docRoot); });
                t.IsBackground = true;
                t.Start();
                Log("static server on " + webPort);
            }
        }
        catch (Exception ex)
        {
            prepError = ex.Message;
            Log("prepare failed: " + ex);
        }
        prepDone = true;
    }

    private static int FreePort()
    {
        TcpListener l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }

    private static bool PortFree(int p)
    {
        try { TcpListener l = new TcpListener(IPAddress.Loopback, p); l.Start(); l.Stop(); return true; } catch { return false; }
    }

    private static bool WaitPort(int port, Process p, int seconds)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end)
        {
            if (p != null && p.HasExited) return false;
            try
            {
                using (TcpClient c = new TcpClient())
                {
                    c.Connect(IPAddress.Loopback, port); // loopback: returns at once, throws when refused
                    return true;
                }
            }
            catch { }
            Thread.Sleep(250);
        }
        return false;
    }

    private static Process Start(string file, string args, string workDir, bool redirectIn)
    {
        ProcessStartInfo psi = new ProcessStartInfo(file, args);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WorkingDirectory = workDir;
        psi.RedirectStandardInput = redirectIn;
        Process p = Process.Start(psi);
        AddToJob(p);
        return p;
    }

    // ---------------- PHP ----------------

    private static void StartPhp()
    {
        status = "بشغّل السيرفر...";
        string php = Path.Combine(appDir, "php");
        string phpExe = Path.Combine(php, "php.exe");
        if (!File.Exists(phpExe)) throw new IOException("php.exe مش موجود جوه البرنامج.");
        string phpCompat = CheckBinary(phpExe, "PHP");
        if (phpCompat != null) throw new IOException(phpCompat);
        string ext = Path.Combine(php, "ext");
        StringBuilder ini = new StringBuilder();
        ini.AppendLine("[PHP]");
        ini.AppendLine("extension_dir=\"" + ext + "\"");
        ini.AppendLine("display_errors=Off");
        ini.AppendLine("log_errors=On");
        ini.AppendLine("error_log=\"" + Path.Combine(root, "php-error.log") + "\"");
        ini.AppendLine("memory_limit=512M");
        ini.AppendLine("upload_max_filesize=256M");
        ini.AppendLine("post_max_size=256M");
        ini.AppendLine("max_execution_time=120");
        ini.AppendLine("short_open_tag=On");
        ini.AppendLine("date.timezone=UTC");
        Directory.CreateDirectory(Path.Combine(root, "sessions"));
        Directory.CreateDirectory(Path.Combine(root, "tmp"));
        ini.AppendLine("session.save_path=\"" + Path.Combine(root, "sessions") + "\"");
        ini.AppendLine("upload_tmp_dir=\"" + Path.Combine(root, "tmp") + "\"");
        string[] exts = { "curl", "fileinfo", "gd", "intl", "mbstring", "exif", "mysqli", "openssl", "pdo_mysql", "pdo_sqlite", "sqlite3", "zip", "gettext", "sockets", "bcmath", "ctype" };
        foreach (string e in exts)
            if (File.Exists(Path.Combine(ext, "php_" + e + ".dll"))) ini.AppendLine("extension=" + e);
        if (dbPort > 0) ini.AppendLine("mysqli.default_port=" + dbPort);
        string ca = Path.Combine(appDir, "ca", "cacert.pem");
        if (File.Exists(ca)) { ini.AppendLine("curl.cainfo=\"" + ca + "\""); ini.AppendLine("openssl.cafile=\"" + ca + "\""); }
        // Old embedded IE (Windows 7) picks a compatibility mode from the page; ask for the newest one.
        string prepend = Path.Combine(root, "shubbak-prepend.php");
        try { File.WriteAllText(prepend, "<?php if (!headers_sent()) { header('X-UA-Compatible: IE=edge'); }\n"); ini.AppendLine("auto_prepend_file=\"" + prepend + "\""); } catch { }
        string iniPath = Path.Combine(root, "php.ini");
        File.WriteAllText(iniPath, ini.ToString());

        string router = Path.Combine(appDir, "router.php");
        File.WriteAllText(router,
            "<?php\n$p = parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);\n$f = $_SERVER['DOCUMENT_ROOT'] . rawurldecode($p);\n" +
            "if ($p !== '/' && file_exists($f)) { return false; }\n" +
            "if ($p === '/' ) { return false; }\n" +
            "$i = $_SERVER['DOCUMENT_ROOT'] . '/index.php';\n" +
            "if (is_file($i)) { $_SERVER['SCRIPT_NAME'] = '/index.php'; $_SERVER['SCRIPT_FILENAME'] = $i; chdir($_SERVER['DOCUMENT_ROOT']); require $i; return true; }\n" +
            "return false;\n");

        string args = "-c \"" + iniPath + "\" -S 127.0.0.1:" + webPort + " -t \"" + docRoot + "\" \"" + router + "\"";
        Log("php " + args);
        phpExeFile = phpExe; phpArgLine = args; phpWorkDir = docRoot;
        phpProc = LaunchPhp();
        if (!WaitPort(webPort, phpProc, 25))
        {
            string code = "";
            try { if (phpProc.HasExited) code = " (كود الخروج " + phpProc.ExitCode + ")"; } catch { }
            throw new IOException("سيرفر PHP مقامش" + code + ". شوف php-error.log و php-stderr.log.");
        }
        Log("php up");
        if (dbPort > 0) ProbeDb();
        try { PhpDiag(phpExe, iniPath); } catch (Exception ex) { Log("php diag: " + ex.Message); }
        try { ScanExternalAssets(docRoot); } catch (Exception ex) { Log("asset scan: " + ex.Message); }
        Thread sup = new Thread(Supervise);
        sup.IsBackground = true;
        sup.Start();
    }

    // Starts php.exe with stderr captured (request lines are dropped, errors and crashes are kept).
    private static Process LaunchPhp()
    {
        ProcessStartInfo psi = new ProcessStartInfo(phpExeFile, phpArgLine);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WorkingDirectory = phpWorkDir;
        psi.RedirectStandardError = true;
        psi.RedirectStandardOutput = true;
        Process p = Process.Start(psi);
        AddToJob(p);
        string errLog = Path.Combine(root, "php-stderr.log");
        DataReceivedEventHandler h = delegate (object o, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            if (System.Text.RegularExpressions.Regex.IsMatch(e.Data, @"\[[23]\d\d\]")) return;
            try
            {
                if (File.Exists(errLog) && new FileInfo(errLog).Length > 1024 * 1024) return;
                File.AppendAllText(errLog, DateTime.Now.ToString("s") + " " + e.Data + Environment.NewLine);
            }
            catch { }
        };
        p.ErrorDataReceived += h;
        p.OutputDataReceived += h;
        p.BeginErrorReadLine();
        p.BeginOutputReadLine();
        return p;
    }

    // If php dies while the window is open (a crash in an extension, a fatal in a bad build),
    // restart it on the same port; after repeated failures serve an Arabic error page on that
    // port so the window shows the reason instead of a blank browser error.
    private static void Supervise()
    {
        while (!stopping)
        {
            Process p = phpProc;
            try { p.WaitForExit(); } catch { return; }
            if (stopping) return;
            int code = -1;
            try { code = p.ExitCode; } catch { }
            Log("php exited unexpectedly, code=" + code);
            if (phpRestarts < 5)
            {
                phpRestarts++;
                try
                {
                    phpProc = LaunchPhp();
                    if (WaitPort(webPort, phpProc, 15)) { Log("php restarted (" + phpRestarts + ")"); continue; }
                }
                catch (Exception ex) { Log("php restart failed: " + ex.Message); }
            }
            ServeErrorPage("سيرفر PHP وقف (كود " + code + ") ومعرفناش نشغله تاني.");
            return;
        }
    }

    private static string Tail(string path, int lines)
    {
        try
        {
            if (!File.Exists(path)) return "";
            string[] all = File.ReadAllLines(path);
            int from = Math.Max(0, all.Length - lines);
            StringBuilder b = new StringBuilder();
            for (int i = from; i < all.Length; i++) b.AppendLine(all[i]);
            return b.ToString();
        }
        catch { return ""; }
    }

    private static string Esc(string t) { return (t ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); }

    private static void ServeErrorPage(string reason)
    {
        try
        {
            StringBuilder h = new StringBuilder();
            h.Append("<!doctype html><meta charset='utf-8'><title>شبّاك</title><body dir='rtl' style='background:#050e1b;color:#f2f7ff;font-family:Segoe UI,Tahoma,sans-serif;padding:32px'>");
            h.Append("<h2 style='color:#ff6a1a'>التطبيق مش قادر يشتغل</h2><p>" + Esc(reason) + "</p>");
            h.Append("<p style='color:#93a9c7'>مكان ملفات السجل:<br><b dir='ltr'>" + Esc(root) + "</b></p>");
            foreach (string f in new[] { "launcher.log", "import-error.log", "php-error.log", "php-stderr.log", "mysql-error.log" })
            {
                string t = Tail(Path.Combine(root, f), 20);
                if (t.Length == 0) continue;
                h.Append("<h4 style='color:#7ac8ff'>" + f + "</h4><pre dir='ltr' style='background:#0b1b31;padding:10px;border-radius:8px;white-space:pre-wrap;color:#d6e7fa'>" + Esc(t) + "</pre>");
            }
            h.Append("<p style='color:#93a9c7'>ابعت الملفات دي للمطوّر لو المشكلة مكملت.</p>");
            byte[] body = Encoding.UTF8.GetBytes(h.ToString());
            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            errListener = new TcpListener(IPAddress.Loopback, webPort);
            errListener.Start(16);
            Log("error page served on " + webPort);
            while (!stopping)
            {
                TcpClient c = errListener.AcceptTcpClient();
                try
                {
                    c.ReceiveTimeout = 2000;
                    NetworkStream ns = c.GetStream();
                    byte[] buf = new byte[4096];
                    try { ns.Read(buf, 0, buf.Length); } catch { }
                    ns.Write(head, 0, head.Length);
                    ns.Write(body, 0, body.Length);
                }
                catch { }
                finally { try { c.Close(); } catch { } }
            }
        }
        catch (Exception ex) { Log("error page: " + ex.Message); }
    }

    // ---------------- payload, lockdown, backup ----------------

    // Writes the zip that rides inside this EXE into %LOCALAPPDATA%\Shubbak\<id>\app, once.
    private static void EnsureExtracted(string exe, long off, long len)
    {
        string id = Cfg("id", "app");
        string ready = Path.Combine(root, "app.ready");
        bool ok = File.Exists(ready) && File.ReadAllText(ready).Trim() == id && Directory.Exists(appDir);
        if (ok) return;
        status = "بفك الملفات لأول مرة (ممكن ياخد شوية)...";
        Log("extracting");
        if (Directory.Exists(appDir)) Directory.Delete(appDir, true);
        Directory.CreateDirectory(appDir);
        using (FileStream fs = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (SubStream sub = new SubStream(fs, off, len))
        using (ZipArchive zip = new ZipArchive(sub, ZipArchiveMode.Read))
        {
            string baseFull = Path.GetFullPath(appDir) + Path.DirectorySeparatorChar;
            foreach (ZipArchiveEntry e in zip.Entries)
            {
                if (e.FullName.EndsWith("/")) continue;
                string dest = Path.GetFullPath(Path.Combine(appDir, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using (Stream src = e.Open())
                using (FileStream outf = new FileStream(dest, FileMode.Create, FileAccess.Write))
                    src.CopyTo(outf, 262144);
            }
        }
        File.WriteAllText(ready, id);
        Log("extracted");
    }

    // The licence is checked again while the app runs, so a subscription that ends at midnight
    // closes the app instead of waiting for the next start.
    private static void StartLicenseWatch()
    {
        if (Cfg("lic", "0") != "1") return;
        try
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 5 * 60 * 1000;
            t.Tick += delegate
            {
                try
                {
                    if (LicenseCheck(DateTime.UtcNow) == null) return;
                    t.Stop();
                    Log("licence ended while running - closing");
                    try { Shutdown(); } catch { }
                    LockDown();
                    try { LicenseOk(); } catch { }
                    try { Application.Exit(); } catch { }
                    try { Environment.Exit(0); } catch { }
                }
                catch (Exception ex) { Log("licence watch: " + ex.Message); }
            };
            t.Start();
        }
        catch (Exception ex) { Log("licence watch start: " + ex.Message); }
    }

    // A refused licence must leave nothing that can open the site: the extracted payload is
    // removed, and only the customer's data folder stays (it is what the backup button reads).
    private static void LockDown()
    {
        try
        {
            if (Directory.Exists(appDir)) Directory.Delete(appDir, true);
            string ready = Path.Combine(root, "app.ready");
            if (File.Exists(ready)) File.Delete(ready);
            string site = Path.Combine(root, "SiteApp.exe");
            if (File.Exists(site)) File.Delete(site);
            Log("locked: payload removed");
        }
        catch (Exception ex) { Log("lockdown: " + ex.Message); }
    }

    // ---- automatic backup ------------------------------------------------------
    // The customer picks a folder and a time on the first run (or the vendor presets both on
    // step 6). The app dumps the database every day at that time, keeps the newest
    // BackupKeep files, and catches up on the next start when the machine was off.
    const int BackupKeepDefault = 5;
    private static string backupFolder, backupTime, backupLast;
    private static NotifyIcon tray;

    private static string BackupCfgPath() { return Path.Combine(root, "backup.cfg"); }

    // How many files to keep. The vendor sets it on step 6; 1 means the new file replaces the
    // old one every day, 5 keeps a rolling set.
    private static int KeepCount()
    {
        int n = BackupKeepDefault;
        if (!int.TryParse(Cfg("bkkeep", "5"), out n)) n = BackupKeepDefault;
        if (n < 1) n = 1;
        if (n > 50) n = 50;
        return n;
    }

    private static void LoadBackupCfg()
    {
        backupFolder = backupTime = backupLast = "";
        try
        {
            if (!File.Exists(BackupCfgPath())) return;
            foreach (string line in File.ReadAllLines(BackupCfgPath()))
            {
                int e = line.IndexOf('=');
                if (e <= 0) continue;
                string k = line.Substring(0, e).Trim(), v = line.Substring(e + 1).Trim();
                if (k == "folder") backupFolder = v;
                else if (k == "time") backupTime = v;
                else if (k == "last") backupLast = v;
            }
        }
        catch { }
    }

    private static void SaveBackupCfg()
    {
        try
        {
            File.WriteAllText(BackupCfgPath(),
                "folder=" + backupFolder + "\r\ntime=" + backupTime + "\r\nlast=" + backupLast + "\r\n");
        }
        catch { }
    }

    // First run: the vendor's presets win, otherwise the customer chooses.
    private static void BackupFirstRun()
    {
        LoadBackupCfg();
        string presetDir = Cfg("bkfolder", "");
        string presetTime = Cfg("bktime", "");
        if (backupFolder.Length == 0 && presetDir.Length > 0)
        {
            backupFolder = presetDir;
            backupTime = presetTime.Length > 0 ? presetTime : "23:00";
            SaveBackupCfg();
            return;
        }
        if (backupFolder.Length > 0) return;
        string dir, time;
        if (Shubbak.Design.BackupDialog.Setup(presetDir, presetTime.Length > 0 ? presetTime : "23:00", out dir, out time))
        {
            backupFolder = dir;
            backupTime = time;
            SaveBackupCfg();
        }
    }

    // Settings can be changed at any time from the icon next to the clock.
    private static void BackupSettings()
    {
        string dir, time;
        if (!Shubbak.Design.BackupDialog.Setup(backupFolder, backupTime, out dir, out time)) return;
        backupFolder = dir;
        backupTime = time;
        SaveBackupCfg();
        MaybeBackup(true);
    }

    private static void MaybeBackup(bool force)
    {
        if (backupFolder == null || backupFolder.Trim().Length == 0) return;
        if (!Directory.Exists(backupFolder))
        {
            try { Directory.CreateDirectory(backupFolder); }
            catch { Log("backup folder missing: " + backupFolder); return; }
        }
        DateTime now = DateTime.Now;
        string today = now.ToString("yyyy-MM-dd");
        if (!force)
        {
            if (backupLast == today) return;
            TimeSpan at;
            if (!TimeSpan.TryParse(backupTime, out at)) at = new TimeSpan(23, 0, 0);
            if (now.TimeOfDay < at) return;
        }
        try
        {
            string path = DumpTo(backupFolder);
            backupLast = today;
            SaveBackupCfg();
            Log("backup done: " + path);
            Balloon("اتعملت نسخة احتياطية", Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            Log("backup failed: " + ex.Message);
            Balloon("النسخة الاحتياطية فشلت", ex.Message);
        }
    }

    // One check a minute; the catch-up for a machine that was off happens on the first tick.
    private static void StartBackupScheduler()
    {
        if (Cfg("db", "none") != "maria") return;
        BackupFirstRun();
        try
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 60000;
            t.Tick += delegate { try { MaybeBackup(false); } catch (Exception ex) { Log("backup tick: " + ex.Message); } };
            t.Start();
        }
        catch (Exception ex) { Log("backup scheduler: " + ex.Message); }
        MaybeBackup(false);
        StartTray();
    }

    private static void Balloon(string title, string text)
    {
        try { if (tray != null) tray.ShowBalloonTip(5000, title, text, ToolTipIcon.Info); } catch { }
    }

    // The app has no window of its own, so the tray icon is where the customer changes the
    // backup settings or takes one now.
    private static void StartTray()
    {
        try
        {
            tray = new NotifyIcon();
            try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            tray.Text = "شبّاك";
            tray.Visible = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Items.Add("نسخ احتياطي الآن", null, delegate { MaybeBackup(true); });
            menu.Items.Add("إعدادات النسخ الاحتياطي", null, delegate { BackupSettings(); });
            menu.Items.Add("فتح مجلد النسخ", null, delegate
            {
                try { if (Directory.Exists(backupFolder)) Process.Start("explorer.exe", "\"" + backupFolder + "\""); } catch { }
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("إغلاق البرنامج", null, delegate { try { Shutdown(); Application.Exit(); } catch { } });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { try { Process.Start("explorer.exe", "\"" + backupFolder + "\""); } catch { } };
        }
        catch (Exception ex) { Log("tray: " + ex.Message); }
    }

    // One file the customer can keep: a zip holding a full dump of the app's database.
    // Works while the app runs and while it is locked (the database is started when needed).
    internal static string DumpTo(string outDir)
    {
        if (Cfg("db", "none") != "maria") throw new IOException("النسخة دي مش فيها قاعدة بيانات.");
        bool started = false;
        if (dbProc == null || dbProc.HasExited)
        {
            if (string.IsNullOrEmpty(bundleExe)) throw new IOException("مقدرتش ألاقي ملف البرنامج.");
            EnsureExtracted(bundleExe, bundleOff, bundleLen);
            StartDatabase();
            started = true;
        }
        try
        {
            string baseDir = Path.Combine(appDir, "maria");
            string bin = Path.Combine(baseDir, "bin");
            string dump = FirstExisting(bin, "mariadb-dump.exe", "mysqldump.exe");
            if (dump == null) throw new IOException("أداة التصدير مش موجودة في النسخة دي.");
            string dbName = Cfg("dbname", "app");
            string user = Cfg("dbuser", "root");
            string pass = Cfg("dbpass", "");
            string stamp = DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
            string tmp = Path.Combine(Path.GetTempPath(), "shubbak-backup-" + stamp);
            Directory.CreateDirectory(tmp);
            string sql = Path.Combine(tmp, dbName + ".sql");
            string cnf = Path.Combine(tmp, "client.cnf");
            File.WriteAllText(cnf, "[client]\r\nuser=" + user + "\r\npassword=" + pass + "\r\nhost=127.0.0.1\r\nport=" + dbPort + "\r\n");
            string args = "--defaults-extra-file=\"" + cnf + "\" --single-transaction --routines --triggers --databases `" + dbName + "`";
            Process p = Start(dump, args, bin, true);
            using (StreamReader r = p.StandardOutput)
            using (StreamWriter w = new StreamWriter(sql, false, new UTF8Encoding(false)))
            {
                string line;
                while ((line = r.ReadLine()) != null) w.WriteLine(line);
            }
            if (!p.WaitForExit(600000)) { try { p.Kill(); } catch { } throw new IOException("التصدير أخد وقت طويل أوي."); }
            if (p.ExitCode != 0) throw new IOException("التصدير فشل. جرب تاني، ولو كرر شوف mysql-error.log.");
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string outZip = Path.Combine(outDir, "shubbak-backup-" + stamp + ".zip");
            if (File.Exists(outZip)) File.Delete(outZip);
            using (ZipArchive z = ZipFile.Open(outZip, ZipArchiveMode.Create))
                z.CreateEntryFromFile(sql, dbName + ".sql", CompressionLevel.Optimal);
            try { Directory.Delete(tmp, true); } catch { }
            PruneBackups(outDir);
            Log("backup written: " + outZip);
            return outZip;
        }
        finally
        {
            if (started)
            {
                try { if (dbProc != null && !dbProc.HasExited) { dbProc.Kill(); dbProc.WaitForExit(10000); } } catch { }
            }
        }
    }

    // Newest BackupKeep files stay; anything older is removed. Only files this app made.
    private static void PruneBackups(string dir)
    {
        try
        {
            string[] files = Directory.GetFiles(dir, "shubbak-backup-*.zip");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int keep = KeepCount();
            for (int i = 0; i < files.Length - keep; i++)
            {
                try { File.Delete(files[i]); Log("backup pruned: " + files[i]); } catch { }
            }
        }
        catch { }
    }

    // The manual button on the locked screen: one zip on the desktop.
    internal static string BackupDatabase()
    {
        string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return DumpTo(dir);
    }

    // ---------------- MariaDB ----------------

    private static string DbFlags(string dataDir, string baseDir)
    {
        string flags = "--no-defaults --datadir=\"" + dataDir + "\" --basedir=\"" + baseDir + "\" --lc-messages-dir=\"" + Path.Combine(baseDir, "share") + "\"" +
            " --character-set-server=utf8mb4 --collation-server=utf8mb4_general_ci" +
            " --sql-mode=NO_ZERO_IN_DATE,NO_ZERO_DATE,NO_ENGINE_SUBSTITUTION --skip-name-resolve" +
            " --max-allowed-packet=1G --innodb-buffer-pool-size=64M --innodb-log-file-size=16M --max-connections=60" +
            " --log-error=\"" + Path.Combine(root, "mysql-error.log") + "\"";
        string extra = Environment.GetEnvironmentVariable("SHUBBAK_DB_EXTRA");
        if (!string.IsNullOrEmpty(extra)) flags += " " + extra;
        return flags;
    }

    private static string FirstExisting(string dir, params string[] names)
    {
        foreach (string n in names) { string p = Path.Combine(dir, n); if (File.Exists(p)) return p; }
        return null;
    }

    private static void StartDatabase()
    {
        string baseDir = Path.Combine(appDir, "maria");
        string bin = Path.Combine(baseDir, "bin");
        string server = FirstExisting(bin, "mysqld.exe", "mariadbd.exe");
        string client = FirstExisting(bin, "mariadb.exe", "mysql.exe");
        if (server == null || client == null) throw new IOException("ملفات قاعدة البيانات ناقصة.");
        string dataDir = Path.Combine(root, "data");
        string flags = DbFlags(dataDir, baseDir);
        string compatMsg = CheckBinary(server, "قاعدة البيانات");
        if (compatMsg != null) throw new IOException(compatMsg);

        if (!Directory.Exists(Path.Combine(dataDir, "mysql")))
        {
            status = "بجهّز قاعدة البيانات لأول مرة...";
            Log("db bootstrap");
            Directory.CreateDirectory(dataDir);
            Process b = Start(server, flags + " --bootstrap", bin, true);
            using (StreamWriter w = new StreamWriter(b.StandardInput.BaseStream, new UTF8Encoding(false)))
            {
                w.Write("create database if not exists mysql;\nuse mysql;\n");
                foreach (string f in new[] { "mysql_system_tables.sql", "mysql_performance_tables.sql", "mysql_system_tables_data.sql", "fill_help_tables.sql" })
                {
                    string sp = Path.Combine(baseDir, "share", f);
                    if (!File.Exists(sp)) { if (f == "mysql_system_tables.sql") throw new IOException("ملف تجهيز القاعدة ناقص: " + f); continue; }
                    w.Write(File.ReadAllText(sp));
                    w.Write("\n");
                }
            }
            if (!b.WaitForExit(240000)) { try { b.Kill(); } catch { } throw new IOException("تجهيز قاعدة البيانات أخد وقت طويل أوي."); }
            string lm = LoaderExitMessage(b.ExitCode, "قاعدة البيانات"); if (lm != null) throw new IOException(lm);
            if (!Directory.Exists(Path.Combine(dataDir, "mysql"))) throw new IOException("تجهيز قاعدة البيانات فشل. شوف mysql-error.log.");
            Log("db bootstrap done rc=" + b.ExitCode);
        }

        status = "بشغّل قاعدة البيانات...";
        bool p3306 = PortFree(3306);
        dbPort = p3306 ? 3306 : FreePort();
        if (!p3306) Log("port 3306 is busy or reserved on this PC, using " + dbPort + " instead");
        Log("db start port " + dbPort);
        dbServer = server; dbBin = bin; dbArgs = flags + " --port=" + dbPort + " --bind-address=127.0.0.1";
        dbProc = Start(server, dbArgs, bin, false);
        if (!WaitPort(dbPort, dbProc, 120))
        {
            LogDbTail("db did not come up");
            string lm2 = dbProc.HasExited ? LoaderExitMessage(dbProc.ExitCode, "قاعدة البيانات") : null;
            if (lm2 != null) throw new IOException(lm2);
            throw new IOException("قاعدة البيانات مقامتش. شوف mysql-error.log." + LastDbErrorLine());
        }
        Log("db listening on 127.0.0.1:" + dbPort + " (pid " + SafePid(dbProc) + ")");
        StartDbWatchdog();

        string dbName = Cfg("dbname", "app");
        string user = Cfg("dbuser", "root");
        string pass = Cfg("dbpass", "");
        StringBuilder sql = new StringBuilder();
        sql.Append("CREATE DATABASE IF NOT EXISTS `" + dbName.Replace("`", "") + "` CHARACTER SET utf8mb4;\n");
        if (user != "root")
        {
            foreach (string h in new[] { "localhost", "127.0.0.1" })
            {
                sql.Append("CREATE USER IF NOT EXISTS '" + user + "'@'" + h + "' IDENTIFIED BY '" + pass + "';\n");
                sql.Append("GRANT ALL PRIVILEGES ON `" + dbName.Replace("`", "") + "`.* TO '" + user + "'@'" + h + "';\n");
            }
            sql.Append("FLUSH PRIVILEGES;\n");
        }
        RunClient(client, "", sql.ToString(), null, 60000);

        string marker = Path.Combine(root, "imported.flag");
        string import = Path.Combine(appDir, "db", "import.sql");
        if (!File.Exists(marker) && File.Exists(import))
        {
            status = "باستورد البيانات (أول مرة بس)...";
            Log("import start (" + new FileInfo(import).Length + " bytes)");
            string cleaned = Path.Combine(root, "import-clean.sql");
            string errLog = Path.Combine(root, "import-error.log");
            try { if (File.Exists(errLog)) File.Delete(errLog); } catch { }
            HashSet<string> rewrite = ScanDumpDbs(import, dbName);
            if (rewrite.Count > 0) Log("dump mentions other database names, will map to " + dbName + ": " + string.Join(", ", new List<string>(rewrite).ToArray()));
            string outText = ""; int rc = 0;
            for (int ipass = 1; ipass <= 3; ipass++)
            {
                SqlCleanStats st = CleanSql(import, cleaned, dbName, rewrite);
                Log("sql cleaned (ipass " + ipass + "): lines=" + st.Lines + " definer=" + st.Definer + " collation=" + st.Collation + " dropped=" + st.Dropped + " qualified=" + st.Qualified + " utf16=" + st.Utf16 + " bom=" + st.Bom);
                rc = RunClient(client, " --force --default-character-set=utf8mb4 --max-allowed-packet=1G \"" + dbName + "\"", null, cleaned, 3600000, out outText);
                Log("import rc=" + rc);
                // "Unknown database 'X'": the dump qualifies names with another database. Map X to ours and run again from a clean database.
                bool again = false;
                foreach (System.Text.RegularExpressions.Match um in System.Text.RegularExpressions.Regex.Matches(outText ?? "", @"Unknown database '([^']+)'"))
                {
                    string n = um.Groups[1].Value;
                    if (!n.Equals(dbName, StringComparison.OrdinalIgnoreCase) && rewrite.Add(n)) { again = true; Log("mapping database name '" + n + "' to '" + dbName + "' and importing again"); }
                }
                if (!again || ipass == 3) break;
                RunClient(client, "", "DROP DATABASE IF EXISTS `" + dbName.Replace("`", "") + "`;\nCREATE DATABASE `" + dbName.Replace("`", "") + "` CHARACTER SET utf8mb4;\n", null, 120000);
            }
            string[] errLines = (outText ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (errLines.Length > 0)
            {
                File.WriteAllText(errLog, "rc=" + rc + "\r\n" + outText, new UTF8Encoding(false));
                Log("import messages (" + errLines.Length + "), first lines:");
                for (int i = 0; i < errLines.Length && i < 15; i++) Log("  mysql: " + errLines[i]);
                if (errLines.Length > 15) Log("  ... full list in import-error.log");
            }
            string cnt;
            RunClient(client, " -N -B -e \"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='" + dbName.Replace("'", "") + "'\"", null, null, 60000, out cnt);
            int tables = 0; int.TryParse((cnt ?? "").Trim(), out tables);
            Log("tables after import: " + tables);
            bool fatal = rc == -1 || (outText ?? "").Contains("ERROR 2003") || (outText ?? "").Contains("ERROR 2013") || (outText ?? "").Contains("ERROR 2006") || (outText ?? "").Contains("ERROR 1045");
            bool hasErr = (outText ?? "").Contains("ERROR ");
            if (fatal || (tables == 0 && (rc != 0 || hasErr)))
            {
                string first = null; foreach (string el in errLines) if (el.StartsWith("ERROR")) { first = el; break; } if (first == null && errLines.Length > 0) first = errLines[0]; if (first == null) first = (rc == -1 ? "انتهت مهلة الاستيراد" : "المستورد رجّع كود " + rc + " من غير رسالة");
                throw new IOException("استيراد ملف SQL فشل: " + first + (errLines.Length > 1 ? " (+" + (errLines.Length - 1) + " رسائل تانية في import-error.log)" : ""));
            }
            if (rc != 0 || hasErr) Log("import finished with warnings (" + errLines.Length + " messages); tables=" + tables + ". continuing.");
            try { File.Delete(cleaned); } catch { }
            File.WriteAllText(marker, "ok");
        }
        Log("db ready");
    }

    private static int RunClient(string client, string extraArgs, string sqlText, string sqlFile, int timeoutMs)
    {
        string o;
        return RunClient(client, extraArgs, sqlText, sqlFile, timeoutMs, out o);
    }

    private static int RunClient(string client, string extraArgs, string sqlText, string sqlFile, int timeoutMs, out string output)
    {
        ProcessStartInfo psi = new ProcessStartInfo(client, "--no-defaults -h127.0.0.1 -P" + dbPort + " -uroot" + extraArgs);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WorkingDirectory = Path.GetDirectoryName(client);
        psi.RedirectStandardInput = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.UTF8;
        psi.StandardErrorEncoding = Encoding.UTF8;
        Process p = Process.Start(psi);
        AddToJob(p);
        StringBuilder sb = new StringBuilder();
        DataReceivedEventHandler h = delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) { if (sb.Length < 2000000) sb.AppendLine(e.Data); } };
        p.OutputDataReceived += h;
        p.ErrorDataReceived += h;
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        try
        {
            using (Stream stdin = p.StandardInput.BaseStream)
            {
                if (sqlText != null)
                {
                    byte[] b = new UTF8Encoding(false).GetBytes(sqlText);
                    stdin.Write(b, 0, b.Length);
                }
                if (sqlFile != null)
                {
                    using (FileStream fs = new FileStream(sqlFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        fs.CopyTo(stdin, 262144);
                }
            }
        }
        catch (IOException) { }
        bool done = p.WaitForExit(timeoutMs);
        if (!done) { try { p.Kill(); } catch { } }
        else p.WaitForExit();
        lock (sb) output = sb.ToString();
        return done ? p.ExitCode : -1;
    }

    private class SqlCleanStats { public long Lines, Definer, Collation, Dropped, Qualified; public bool Utf16, Bom; }

    private static readonly System.Text.RegularExpressions.Regex ReDefiner = new System.Text.RegularExpressions.Regex(
        @"DEFINER\s*=\s*(`[^`]*`|'[^']*'|""[^""]*""|[\w$]+)(\s*@\s*(`[^`]*`|'[^']*'|""[^""]*""|[\w$%.\-]+))?\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex ReDropLine = new System.Text.RegularExpressions.Regex(
        @"^\s*(USE\s+[`'""\w]|CREATE\s+DATABASE\b|CREATE\s+SCHEMA\b|DROP\s+DATABASE\b|DROP\s+SCHEMA\b|SET\s+@@(SESSION|GLOBAL)\.(SQL_LOG_BIN|GTID_PURGED)|SET\s+@MYSQLDUMP_TEMP_LOG_BIN|SET\s+@@GLOBAL\.GTID_PURGED)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex ReCollate = new System.Text.RegularExpressions.Regex(
        @"utf8mb4_0900_(ai|as)_(ci|cs)|utf8mb4_0900_bin|utf8mb4_(de|es|fr|ru|ja|zh|tr|pl|cs|da|hr|hu|is|la|lt|lv|ro|ru|sk|sl|sv|vi|ar)_0900_[a-z_]+|utf8mb3_", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string FixCollate(System.Text.RegularExpressions.Match m)
    {
        string v = m.Value.ToLowerInvariant();
        if (v == "utf8mb3_") return "utf8_";
        if (v.EndsWith("_bin") || v.EndsWith("_as_cs")) return "utf8mb4_bin";
        return "utf8mb4_general_ci";
    }

    // Streams the dump into a cleaned copy: strips BOM / UTF-16, DEFINER=, MySQL 8 collations,
    // CREATE DATABASE / USE lines that point at another database name, and fixes DELIMITER
    // lines that end in a Windows CR. Data lines keep their exact bytes.
    private static HashSet<string> ScanDumpDbs(string src, string dbName)
    {
        HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            System.Text.RegularExpressions.Regex re = new System.Text.RegularExpressions.Regex(
                @"^\s*(?:/\*!\d+\s*)?(?:USE\s+|CREATE\s+(?:DATABASE|SCHEMA)\s+(?:IF\s+NOT\s+EXISTS\s+)?)(`[^`]+`|'[^']+'|""[^""]+""|[\w$]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            using (FileStream fi = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader r = new StreamReader(fi, new UTF8Encoding(false), true, 1 << 20))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.Length > 600) continue;
                    string t = line.TrimStart('\uFEFF', ' ', '\t');
                    if (!(t.StartsWith("USE", StringComparison.OrdinalIgnoreCase) || t.StartsWith("CREATE", StringComparison.OrdinalIgnoreCase) || t.StartsWith("/*!"))) continue;
                    System.Text.RegularExpressions.Match m = re.Match(t);
                    if (!m.Success) continue;
                    string n = m.Groups[1].Value.Trim('`', '\'', '"');
                    if (n.Length > 0 && !n.Equals(dbName, StringComparison.OrdinalIgnoreCase)) set.Add(n);
                }
            }
        }
        catch { }
        return set;
    }

    private static SqlCleanStats CleanSql(string src, string dst, string dbName, HashSet<string> rewrite)
    {
        SqlCleanStats st = new SqlCleanStats();
        using (FileStream fi = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            byte[] bom = new byte[3];
            int n = fi.Read(bom, 0, 3);
            fi.Position = 0;
            Encoding enc = new UTF8Encoding(false);
            if (n >= 2 && bom[0] == 0xFF && bom[1] == 0xFE) { enc = Encoding.Unicode; st.Utf16 = true; }
            else if (n >= 2 && bom[0] == 0xFE && bom[1] == 0xFF) { enc = Encoding.BigEndianUnicode; st.Utf16 = true; }
            else if (n >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF) st.Bom = true;
            using (StreamReader r = new StreamReader(fi, enc, true, 1 << 20))
            using (StreamWriter w = new StreamWriter(new FileStream(dst, FileMode.Create, FileAccess.Write), new UTF8Encoding(false), 1 << 20))
            {
                w.NewLine = "\n";
                w.Write("SET NAMES utf8mb4;\nSET FOREIGN_KEY_CHECKS=0;\nSET UNIQUE_CHECKS=0;\nSET SQL_MODE='NO_AUTO_VALUE_ON_ZERO';\n");
                StringBuilder line = new StringBuilder();
                bool first = true;
                int c;
                while (true)
                {
                    line.Length = 0;
                    bool any = false;
                    while ((c = r.Read()) >= 0) { any = true; line.Append((char)c); if (c == '\n') break; }
                    if (!any) break;
                    if (first) { first = false; if (line.Length > 0 && line[0] == '\uFEFF') { line.Remove(0, 1); st.Bom = true; } }
                    st.Lines++;
                    string t = line.ToString();
                    if (t.Length < 100000 || t.TrimStart().StartsWith("/*") || t.TrimStart().StartsWith("CREATE", StringComparison.OrdinalIgnoreCase))
                    {
                        if (ReDropLine.IsMatch(t) && !(t.IndexOf("VALUES", StringComparison.OrdinalIgnoreCase) >= 0)) { st.Dropped++; w.Write("\n"); continue; }
                    }
                    string tt = t.TrimStart();
                    if (tt.StartsWith("/*!") && ReDropLine.IsMatch(System.Text.RegularExpressions.Regex.Replace(tt, @"^/\*!\d*\s*", "")) && t.Length < 2000) { st.Dropped++; w.Write("\n"); continue; }
                    if (t.StartsWith("DELIMITER", StringComparison.OrdinalIgnoreCase)) t = t.TrimEnd('\r', '\n', ' ', '\t') + "\n";
                    if (rewrite != null && rewrite.Count > 0 && t.IndexOf("`.", StringComparison.Ordinal) >= 0)
                    {
                        foreach (string other in rewrite)
                        {
                            string q = "`" + other + "`.";
                            if (t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                t = t.Replace(q, "`" + dbName.Replace("`", "") + "`.");
                                if (t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) t = System.Text.RegularExpressions.Regex.Replace(t, System.Text.RegularExpressions.Regex.Escape(q), "`" + dbName.Replace("`", "").Replace("$", "$$") + "`.", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                st.Qualified++;
                            }
                        }
                    }
                    if (t.IndexOf("DEFINER", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string t2 = ReDefiner.Replace(t, "");
                        if (!ReferenceEquals(t2, t) && t2 != t) { st.Definer++; t = t2; }
                    }
                    if (t.IndexOf("utf8mb", StringComparison.OrdinalIgnoreCase) >= 0 && (t.IndexOf("0900", StringComparison.Ordinal) >= 0 || t.IndexOf("utf8mb3_", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        string t2 = ReCollate.Replace(t, new System.Text.RegularExpressions.MatchEvaluator(FixCollate));
                        if (t2 != t) { st.Collation++; t = t2; }
                    }
                    w.Write(t);
                }
                w.Write("\nSET FOREIGN_KEY_CHECKS=1;\n");
            }
        }
        return st;
    }

    // ---------------- static server ----------------

    private static readonly Dictionary<string, string> Mime = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { ".html", "text/html; charset=utf-8" }, { ".htm", "text/html; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
        { ".js", "application/javascript; charset=utf-8" }, { ".mjs", "application/javascript; charset=utf-8" }, { ".json", "application/json; charset=utf-8" },
        { ".txt", "text/plain; charset=utf-8" }, { ".xml", "application/xml" }, { ".svg", "image/svg+xml" }, { ".png", "image/png" },
        { ".jpg", "image/jpeg" }, { ".jpeg", "image/jpeg" }, { ".gif", "image/gif" }, { ".webp", "image/webp" }, { ".ico", "image/x-icon" },
        { ".woff", "font/woff" }, { ".woff2", "font/woff2" }, { ".ttf", "font/ttf" }, { ".otf", "font/otf" }, { ".mp4", "video/mp4" },
        { ".webm", "video/webm" }, { ".mp3", "audio/mpeg" }, { ".wav", "audio/wav" }, { ".pdf", "application/pdf" }, { ".wasm", "application/wasm" },
        { ".map", "application/json" }
    };

    private static void StaticLoop(TcpListener l, string dir)
    {
        while (true)
        {
            TcpClient c;
            try { c = l.AcceptTcpClient(); } catch { return; }
            ThreadPool.QueueUserWorkItem(delegate (object o)
            {
                try { Serve(c, dir); } catch { } finally { try { c.Close(); } catch { } }
            });
        }
    }

    private static void Serve(TcpClient c, string dir)
    {
        c.ReceiveTimeout = 15000;
        c.SendTimeout = 30000;
        NetworkStream ns = c.GetStream();
        StringBuilder head = new StringBuilder();
        byte[] one = new byte[1];
        while (head.Length < 16384)
        {
            int r = ns.Read(one, 0, 1);
            if (r <= 0) return;
            head.Append((char)one[0]);
            int n = head.Length;
            if (n >= 4 && head[n - 4] == '\r' && head[n - 3] == '\n' && head[n - 2] == '\r' && head[n - 1] == '\n') break;
        }
        string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
        string[] req = lines[0].Split(' ');
        if (req.Length < 2) return;
        string method = req[0].ToUpperInvariant();
        string path = req[1];
        int q = path.IndexOfAny(new[] { '?', '#' });
        if (q >= 0) path = path.Substring(0, q);
        try { path = Uri.UnescapeDataString(path); } catch { }
        string rangeHdr = null;
        foreach (string ln in lines)
            if (ln.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) rangeHdr = ln.Substring(6).Trim();

        if (method != "GET" && method != "HEAD") { Send(ns, 405, "Method Not Allowed", "text/plain", Encoding.UTF8.GetBytes("405"), false); return; }
        string rel = path.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        string full = Path.GetFullPath(Path.Combine(dir, rel));
        string baseFull = Path.GetFullPath(dir);
        if (!full.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase)) { Send(ns, 403, "Forbidden", "text/plain", Encoding.UTF8.GetBytes("403"), false); return; }
        if (Directory.Exists(full))
        {
            string idx = FirstExisting(full, "index.html", "index.htm");
            if (idx == null) { Send(ns, 404, "Not Found", "text/html; charset=utf-8", Encoding.UTF8.GetBytes("<h1>404</h1>"), method == "HEAD"); return; }
            full = idx;
        }
        else if (!File.Exists(full) && File.Exists(full + ".html")) full = full + ".html";
        if (!File.Exists(full)) { Send(ns, 404, "Not Found", "text/html; charset=utf-8", Encoding.UTF8.GetBytes("<h1>404 - الصفحة مش موجودة</h1>"), method == "HEAD"); return; }

        string mime;
        if (!Mime.TryGetValue(Path.GetExtension(full), out mime)) mime = "application/octet-stream";
        using (FileStream fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            long total = fs.Length, start = 0, end = total - 1;
            int code = 200; string msg = "OK";
            if (rangeHdr != null && rangeHdr.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
            {
                string[] pr = rangeHdr.Substring(6).Split('-');
                long a, b;
                if (pr.Length == 2)
                {
                    if (pr[0].Length > 0 && long.TryParse(pr[0], out a))
                    {
                        start = a;
                        if (pr[1].Length > 0 && long.TryParse(pr[1], out b)) end = Math.Min(b, total - 1);
                        if (start <= end && start < total) { code = 206; msg = "Partial Content"; }
                        else { start = 0; end = total - 1; }
                    }
                    else if (pr[0].Length == 0 && long.TryParse(pr[1], out b) && b > 0)
                    {
                        start = Math.Max(0, total - b); end = total - 1; code = 206; msg = "Partial Content";
                    }
                }
            }
            long count = end - start + 1;
            if (count < 0) count = 0;
            StringBuilder h = new StringBuilder();
            h.Append("HTTP/1.1 " + code + " " + msg + "\r\n");
            h.Append("Content-Type: " + mime + "\r\nX-UA-Compatible: IE=edge\r\nContent-Length: " + count + "\r\nAccept-Ranges: bytes\r\nCache-Control: no-cache\r\nConnection: close\r\n");
            if (code == 206) h.Append("Content-Range: bytes " + start + "-" + end + "/" + total + "\r\n");
            h.Append("\r\n");
            byte[] hb = Encoding.ASCII.GetBytes(h.ToString());
            ns.Write(hb, 0, hb.Length);
            if (method == "HEAD") return;
            fs.Seek(start, SeekOrigin.Begin);
            byte[] buf = new byte[65536];
            long left = count;
            while (left > 0)
            {
                int rd = fs.Read(buf, 0, (int)Math.Min(buf.Length, left));
                if (rd <= 0) break;
                ns.Write(buf, 0, rd);
                left -= rd;
            }
        }
    }

    private static void Send(NetworkStream ns, int code, string msg, string mime, byte[] body, bool headOnly)
    {
        string h = "HTTP/1.1 " + code + " " + msg + "\r\nContent-Type: " + mime + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
        byte[] hb = Encoding.ASCII.GetBytes(h);
        ns.Write(hb, 0, hb.Length);
        if (!headOnly) ns.Write(body, 0, body.Length);
    }

    // ---------------- window ----------------

    private static void OpenOnly(string url)
    {
        foreach (LauncherProgram.Candidate cand in LauncherProgram.BuildCandidates())
        {
            if (!cand.AppMode || !File.Exists(cand.Path)) continue;
            try { Process.Start(cand.Path, "--app=\"" + url + "\" --user-data-dir=\"" + Path.Combine(root, "browser") + "\""); return; } catch { }
        }
    }

    private static bool ProfileLocked(string profile)
    {
        try
        {
            string lf = Path.Combine(profile, "lockfile");
            if (!File.Exists(lf)) return false;
            using (new FileStream(lf, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            return false;
        }
        catch (IOException) { return true; }
        catch { return false; }
    }

    // The Firefox ESR 115 that was packed inside this app: an isolated profile, no first-run pages, no update checks,
    // no tabs / address bar (so it looks like an app window), and nothing changed on the PC.
    private static bool BundledFirefoxWanted()
    {
        string ff = Path.Combine(appDir, "firefox", "firefox.exe");
        if (!File.Exists(ff)) return false;
        if (Environment.GetEnvironmentVariable("SHUBBAK_BROWSER") == "system") return false;
        if (Environment.GetEnvironmentVariable("SHUBBAK_BROWSER") == "bundled") return true;
        Version v = Environment.OSVersion.Version;
        if (v.Major < 6 || (v.Major == 6 && v.Minor < 2)) return true;   // Windows 7 and older
        foreach (LauncherProgram.Candidate cand in LauncherProgram.BuildCandidates())
            if (cand.AppMode && File.Exists(cand.Path)) return false;      // a modern Chromium browser is there: use it
        return true;
    }

    private static bool RunBundledFirefox(string url)
    {
        try
        {
            string dir = Path.Combine(appDir, "firefox");
            string ff = Path.Combine(dir, "firefox.exe");
            string prof = Path.Combine(root, "ffprofile");
            Directory.CreateDirectory(Path.Combine(prof, "chrome"));
            Directory.CreateDirectory(Path.Combine(dir, "distribution"));
            File.WriteAllText(Path.Combine(dir, "distribution", "policies.json"),
                "{\"policies\":{\"DisableAppUpdate\":true,\"DontCheckDefaultBrowser\":true,\"DisableTelemetry\":true,\"DisableFirefoxStudies\":true,\"DisablePocket\":true,\"DisableProfileImport\":true,\"NoDefaultBookmarks\":true,\"OverrideFirstRunPage\":\"\",\"OverridePostUpdatePage\":\"\",\"DisableDefaultBrowserAgent\":true,\"DisableSystemAddonUpdate\":true}}");
            File.WriteAllText(Path.Combine(prof, "user.js"),
                "user_pref(\"toolkit.legacyUserProfileCustomizations.stylesheets\", true);\n" +
                "user_pref(\"browser.tabs.inTitlebar\", 1);\n" +
                "user_pref(\"browser.toolbars.bookmarks.visibility\", \"never\");\n" +
                "user_pref(\"ui.key.menuAccessKeyFocuses\", false);\n" +
                "user_pref(\"browser.tabs.drawInTitlebar\", true);\n" +
                "user_pref(\"browser.download.alwaysOpenPanel\", false);\n" +
                "user_pref(\"browser.shell.checkDefaultBrowser\", false);\n" +
                "user_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");\n" +
                "user_pref(\"startup.homepage_welcome_url\", \"\");\n" +
                "user_pref(\"startup.homepage_welcome_url.additional\", \"\");\n" +
                "user_pref(\"browser.aboutwelcome.enabled\", false);\n" +
                "user_pref(\"browser.rights.3.shown\", true);\n" +
                "user_pref(\"browser.startup.page\", 0);\n" +
                "user_pref(\"browser.tabs.warnOnClose\", false);\n" +
                "user_pref(\"browser.warnOnQuit\", false);\n" +
                "user_pref(\"browser.sessionstore.resume_from_crash\", false);\n" +
                "user_pref(\"browser.newtabpage.enabled\", false);\n" +
                "user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);\n" +
                "user_pref(\"datareporting.healthreport.uploadEnabled\", false);\n" +
                "user_pref(\"toolkit.telemetry.enabled\", false);\n" +
                "user_pref(\"app.update.auto\", false);\n" +
                "user_pref(\"app.update.enabled\", false);\n" +
                "user_pref(\"app.normandy.enabled\", false);\n" +
                "user_pref(\"extensions.update.enabled\", false);\n" +
                "user_pref(\"network.captive-portal-service.enabled\", false);\n" +
                "user_pref(\"browser.disableResetPrompt\", true);\n" +
                "user_pref(\"browser.contentblocking.introCount\", 99);\n" +
                "user_pref(\"intl.accept_languages\", \"ar, en-US, en\");\n" +
                "user_pref(\"layout.css.prefers-color-scheme.content-override\", 2);\n");
            File.WriteAllText(Path.Combine(prof, "chrome", "userChrome.css"),
                "@namespace url(\"http://www.mozilla.org/keymaster/gatekeeper/there.is.only.xul\");\n" +
                "#nav-bar, #PersonalToolbar, #toolbar-menubar, #sidebar-box, #sidebar-splitter, #tabbrowser-tabs, #new-tab-button, #tabs-newtab-button, #alltabs-button, #firefox-view-button, #private-browsing-indicator-with-label { display: none !important; }\n" +
                "#TabsToolbar { height: 30px !important; min-height: 0 !important; background: transparent !important; }\n");            Stopwatch sw = Stopwatch.StartNew();
            bool kiosk = Cfg("kiosk", "0") == "1" || Environment.GetEnvironmentVariable("SHUBBAK_KIOSK") == "1";
            Process p = Process.Start(ff, "-no-remote -profile \"" + prof + "\" " + (kiosk ? "-kiosk " : "-new-window ") + "\"" + url + "\"");
            Log("window via bundled Firefox ESR 115 (" + ff + ")");
            p.WaitForExit();
            Thread.Sleep(1500);
            int guard = 0;
            while (ProfileLockedFx(prof) && guard++ < 86400) Thread.Sleep(1000);
            if (sw.ElapsedMilliseconds > 4000) return true;
            Log("bundled Firefox exited fast (" + sw.ElapsedMilliseconds + " ms), trying other browsers");
        }
        catch (Exception ex) { Log("bundled Firefox failed: " + ex.Message); }
        return false;
    }

    private static bool ProfileLockedFx(string profile)
    {
        try
        {
            string lf = Path.Combine(profile, "parent.lock");
            if (!File.Exists(lf)) return false;
            using (new FileStream(lf, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            return false;
        }
        catch (IOException) { return true; }
        catch { return false; }
    }

    private static void RunWindow(string url)
    {
        string profile = Path.Combine(root, "browser");
        try { if (BundledFirefoxWanted() && RunBundledFirefox(url)) return; } catch (Exception ex) { Log("bundled browser: " + ex.Message); }
        foreach (LauncherProgram.Candidate cand in LauncherProgram.BuildCandidates())
        {
            if (!cand.AppMode || !File.Exists(cand.Path)) continue;
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                Process p = Process.Start(cand.Path, "--app=\"" + url + "\" --user-data-dir=\"" + profile + "\" --no-first-run --no-default-browser-check --disable-background-mode");
                Log("window via " + cand.Path);
                p.WaitForExit();
                // Chromium can hand the window to another process and exit; the profile's
                // lockfile stays locked while any browser process of this profile is alive.
                Thread.Sleep(1500);
                int guard = 0;
                while (ProfileLocked(profile) && guard++ < 86400) Thread.Sleep(1000);
                if (sw.ElapsedMilliseconds > 4000) return;
                Log("browser exited fast, trying next");
            }
            catch (Exception ex) { Log("browser failed: " + ex.Message); }
        }
        // No Chromium browser (Windows 7 and older, or none installed): show the page in
        // the Windows built-in IE engine inside our own window. Closing it ends the app.
        try { RunIeWindow(url); return; } catch (Exception ex) { Log("embedded window failed: " + ex.Message); }
        // Last resort: open the default browser and keep the servers alive
        // until the user closes the small control window.
        try { Process.Start(url); } catch (Exception ex) { Log("default browser: " + ex.Message); }
        using (ControlForm f = new ControlForm(url, root)) { f.ShowDialog(); }
    }

    private static void ShowBusy()
    {
        using (Form f = new Form())
        {
            f.Text = "شبّاك";
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false; f.ControlBox = false;
            f.ClientSize = new Size(420, 110);
            f.BackColor = Color.FromArgb(5, 14, 27);
            f.RightToLeft = RightToLeft.Yes;
            Label l = new Label();
            l.ForeColor = Color.FromArgb(242, 247, 255);
            l.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            l.SetBounds(10, 20, 400, 30);
            l.TextAlign = ContentAlignment.MiddleCenter;
            ProgressBar pb = new ProgressBar();
            pb.Style = ProgressBarStyle.Marquee;
            pb.SetBounds(30, 66, 360, 14);
            f.Controls.Add(l); f.Controls.Add(pb);
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 300;
            t.Tick += delegate { l.Text = status; if (prepDone) f.Close(); };
            t.Start();
            f.ShowDialog();
            t.Stop();
        }
    }

    private sealed class ControlForm : Form
    {
        public ControlForm(string url, string rootDir)
        {
            Text = "شبّاك - التطبيق شغال";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(460, 150);
            BackColor = Color.FromArgb(5, 14, 27);
            RightToLeft = RightToLeft.Yes;
            Label l = new Label();
            l.Text = "التطبيق شغال على:\n" + url + "\nمفيش متصفح يدعم نافذة التطبيق، فاتفتح في المتصفح العادي. اقفل النافذة دي لما تخلص.";
            l.ForeColor = Color.FromArgb(242, 247, 255);
            l.SetBounds(14, 10, 432, 80);
            Button b = new Button();
            b.Text = "إيقاف وإغلاق";
            b.SetBounds(150, 100, 160, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(255, 106, 26);
            b.ForeColor = Color.White;
            b.Click += delegate { Close(); };
            Controls.Add(l); Controls.Add(b);
            string stopFile = Path.Combine(rootDir, "stop.flag");
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 1000;
            t.Tick += delegate { if (File.Exists(stopFile)) { try { File.Delete(stopFile); } catch { } Close(); } };
            t.Start();
        }
    }

    // ---------------- shutdown + job object ----------------

    private static void Shutdown()
    {
        stopping = true;
        try { if (errListener != null) errListener.Stop(); } catch { }
        try { if (lanListener != null) lanListener.Stop(); } catch { }
        try
        {
            if (dbProc != null && !dbProc.HasExited)
            {
                try
                {
                    string client = FirstExisting(Path.Combine(appDir, "maria", "bin"), "mariadb.exe", "mysql.exe");
                    if (client != null) RunClient(client, " -e \"SHUTDOWN\"", null, null, 15000);
                }
                catch { }
                if (!dbProc.WaitForExit(20000)) { try { dbProc.Kill(); } catch { } }
            }
        }
        catch { }
        try { if (phpProc != null && !phpProc.HasExited) phpProc.Kill(); } catch { }
        try { if (staticListener != null) staticListener.Stop(); } catch { }
        Log("shutdown");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit;
        public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attr, string name);
    [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
    [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);

    // Children die with the launcher even if it is killed from Task Manager.
    private static void MakeJob()
    {
        try
        {
            job = CreateJobObject(IntPtr.Zero, null);
            JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = 0x2000;
            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(info, ptr, false);
            if (!SetInformationJobObject(job, 9, ptr, (uint)size)) job = IntPtr.Zero;
            Marshal.FreeHGlobal(ptr);
        }
        catch { job = IntPtr.Zero; }
    }

    private static void AddToJob(Process p)
    {
        try { if (job != IntPtr.Zero) AssignProcessToJobObject(job, p.Handle); } catch { }
    }
}

// Read-only window over part of a stream (the zip appended to the exe).
internal sealed class SubStream : Stream
{
    private readonly Stream inner; private readonly long start, length; private long pos;
    public SubStream(Stream s, long start, long length) { inner = s; this.start = start; this.length = length; }
    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return true; } }
    public override bool CanWrite { get { return false; } }
    public override long Length { get { return length; } }
    public override long Position { get { return pos; } set { pos = value; } }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count)
    {
        long left = length - pos;
        if (left <= 0) return 0;
        if (count > left) count = (int)left;
        inner.Position = start + pos;
        int n = inner.Read(buffer, offset, count);
        pos += n;
        return n;
    }
    public override long Seek(long offset, SeekOrigin origin)
    {
        if (origin == SeekOrigin.Begin) pos = offset; else if (origin == SeekOrigin.Current) pos += offset; else pos = length + offset;
        return pos;
    }
    public override void SetLength(long value) { throw new NotSupportedException(); }
    public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
}
