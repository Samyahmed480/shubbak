using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

// Finds, downloads and packs the portable PHP / MariaDB the bundle needs.
internal static class Runtimes
{
    public static readonly string[] PhpVersions = { "8.3.37", "8.2.36", "8.1.34" };
    // "Windows 7 mode": PHP 7.4 + MariaDB 10.4, the newest lines whose binaries still start on Windows 7 SP1.
    public static bool Win7 = false;
    public static string MariaVersion { get { return Win7 ? "10.4.34" : "10.11.20"; } }

    public static string CacheRoot
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shubbak", "runtimes"); }
    }

    private static string Vc(string v) { return v.StartsWith("7.") ? "vc15" : "vs16"; }
    public static string PhpUrl(string v) { return "https://downloads.php.net/~windows/releases/php-" + v + "-nts-Win32-" + Vc(v) + "-x64.zip"; }
    public static string PhpArchiveUrl(string v) { return "https://downloads.php.net/~windows/releases/archives/php-" + v + "-nts-Win32-" + Vc(v) + "-x64.zip"; }
    public static string MariaUrl { get { return "https://archive.mariadb.org/mariadb-" + MariaVersion + "/winx64-packages/mariadb-" + MariaVersion + "-winx64.zip"; } }

    // Offline pack: a "runtimes" folder next to the builder (or one level up) holding
    // php-8.3.37.zip, mariadb-10.11.20.zip, cacert.pem ... When a file is there nothing is downloaded.
    public static IEnumerable<string> PackDirs()
    {
        List<string> l = new List<string>();
        try
        {
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            l.Add(Path.Combine(exeDir, "runtimes"));
            l.Add(Path.Combine(exeDir, "Runtimes"));
            string up = Path.GetDirectoryName(exeDir);
            if (!string.IsNullOrEmpty(up)) l.Add(Path.Combine(up, "runtimes"));
            l.Add(Path.Combine(Environment.CurrentDirectory, "runtimes"));
        }
        catch { }
        return l;
    }

    // Looks for a ready zip (or an unpacked folder with the marker file) in the offline pack.
    private static string FromPack(string baseName, string marker, string finalDir, Action<string> log)
    {
        foreach (string d in PackDirs())
        {
            try
            {
                string unpacked = Path.Combine(d, baseName);
                if (File.Exists(Path.Combine(unpacked, marker))) { log(baseName + " من الحزمة الجاهزة (من غير نت)."); return unpacked; }
                string zip = Path.Combine(d, baseName + ".zip");
                if (!File.Exists(zip)) continue;
                log("بفك " + baseName + " من الحزمة الجاهزة (من غير نت)...");
                string tmp = finalDir + ".tmp";
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(Path.GetDirectoryName(finalDir));
                ZipFile.ExtractToDirectory(zip, tmp);
                string[] subs = Directory.GetDirectories(tmp);
                string inner = (subs.Length == 1 && !File.Exists(Path.Combine(tmp, marker))) ? subs[0] : tmp;
                if (Directory.Exists(finalDir)) Directory.Delete(finalDir, true);
                Directory.Move(inner, finalDir);
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
                return finalDir;
            }
            catch (Exception ex) { log("تحذير: الحزمة الجاهزة " + baseName + " فيها مشكلة (" + ex.Message + ")."); }
        }
        return null;
    }

    // Accepts the php folder itself, or a parent (e.g. C:\xampp) that has php\php.exe. Null if none or empty.
    public static string FindPhpDir(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        if (File.Exists(Path.Combine(dir, "php.exe"))) return dir;
        string sub = Path.Combine(dir, "php");
        if (File.Exists(Path.Combine(sub, "php.exe"))) return sub;
        return null;
    }

    public static string FindMariaDir(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        if (File.Exists(Path.Combine(dir, "bin", "mysqld.exe")) || File.Exists(Path.Combine(dir, "bin", "mariadbd.exe"))) return dir;
        string sub = Path.Combine(dir, "mysql");
        if (File.Exists(Path.Combine(sub, "bin", "mysqld.exe")) || File.Exists(Path.Combine(sub, "bin", "mariadbd.exe"))) return sub;
        return null;
    }

    // Returns a folder with php.exe. customDir wins; XAMPP is not guessed silently.
    public static string EnsurePhp(string version, string customDir, Action<string> log)
    {
        if (!string.IsNullOrEmpty(customDir))
        {
            if (!File.Exists(Path.Combine(customDir, "php.exe"))) throw new IOException("مفيش php.exe في المجلد: " + customDir);
            return customDir;
        }
        string dir = Path.Combine(CacheRoot, "php-" + version);
        if (File.Exists(Path.Combine(dir, "php.exe"))) { log("PHP " + version + " موجود جاهز."); return dir; }
        string packed = FromPack("php-" + version, "php.exe", dir, log);
        if (packed != null) return packed;
        string zip = Path.Combine(CacheRoot, "php-" + version + ".zip");
        Directory.CreateDirectory(CacheRoot);
        DownloadAny(new[] { PhpUrl(version), PhpArchiveUrl(version), "https://windows.php.net/downloads/releases/archives/php-" + version + "-nts-Win32-" + Vc(version) + "-x64.zip" }, zip, "PHP " + version, log);
        log("بفك PHP...");
        string tmp = dir + ".tmp";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        ZipFile.ExtractToDirectory(zip, tmp);
        Directory.Move(tmp, dir);
        try { File.Delete(zip); } catch { }
        return dir;
    }

    public static string EnsureMaria(string customDir, Action<string> log)
    {
        if (!string.IsNullOrEmpty(customDir))
        {
            string b = Path.Combine(customDir, "bin");
            if (!File.Exists(Path.Combine(b, "mysqld.exe")) && !File.Exists(Path.Combine(b, "mariadbd.exe")))
                throw new IOException("مفيش mysqld.exe في المجلد: " + b);
            return customDir;
        }
        string dir = Path.Combine(CacheRoot, "mariadb-" + MariaVersion);
        if (File.Exists(Path.Combine(dir, "bin", "mysqld.exe"))) { log("MariaDB " + MariaVersion + " موجود جاهز."); return dir; }
        string packedM = FromPack("mariadb-" + MariaVersion, Path.Combine("bin", "mysqld.exe"), dir, log);
        if (packedM != null) return packedM;
        string zip = Path.Combine(CacheRoot, "mariadb-" + MariaVersion + ".zip");
        Directory.CreateDirectory(CacheRoot);
        DownloadAny(new[] { MariaUrl, "https://mirror.mariadb.org/mariadb-" + MariaVersion + "/winx64-packages/mariadb-" + MariaVersion + "-winx64.zip" }, zip, "MariaDB " + MariaVersion, log);
        log("بفك MariaDB...");
        string tmp = dir + ".tmp";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        ZipFile.ExtractToDirectory(zip, tmp);
        string[] subs = Directory.GetDirectories(tmp);
        string inner = subs.Length == 1 ? subs[0] : tmp;
        Directory.Move(inner, dir);
        try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
        try { File.Delete(zip); } catch { }
        return dir;
    }

    // ---- bundled browser: Firefox ESR 115 (the last Firefox that runs on Windows 7), official Mozilla build, MPL 2.0 ----
    public const string FirefoxVersion = "115.46.0esr";
    private const string FirefoxSha512 = "5a44dea1b588ac3075e03c70931fcecc133009010af6b53c7f541321e40422793f0aab822154bc620a3c8fe8a2584b6d2f990dfe12cd6026efaa75e6009113ab";
    private static readonly string[] FirefoxTrim = { "gmp-clearkey", "uninstall", "crashreporter.exe", "crashreporter.ini", "default-browser-agent.exe", "defaultagent.ini", "defaultagent_localized.ini", "maintenanceservice.exe", "maintenanceservice_installer.exe", "minidump-analyzer.exe", "pingsender.exe", "updater.exe", "updater.ini", "update-settings.ini", "precomplete", "removed-files", "firefox.VisualElementsManifest.xml", "private_browsing.exe", "private_browsing.VisualElementsManifest.xml" };
    // firefox.exe may sit at the top, in core\\, or in a single wrapper folder, depending on how the zip was made.
    private static string FindFirefoxRoot(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return null;
            foreach (string f in Directory.GetFiles(dir, "firefox.exe", SearchOption.AllDirectories))
            {
                string d = Path.GetDirectoryName(f);
                if (File.Exists(Path.Combine(d, "xul.dll")) || File.Exists(Path.Combine(d, "omni.ja"))) return d;
            }
        }
        catch { }
        return null;
    }

    private static string RunTool(string exe, string args, int ms, Action<string> log)
    {
        System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe, args);
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
        {
            System.Threading.Tasks.Task<string> so = System.Threading.Tasks.Task.Factory.StartNew(() => p.StandardOutput.ReadToEnd());
            System.Threading.Tasks.Task<string> se = System.Threading.Tasks.Task.Factory.StartNew(() => p.StandardError.ReadToEnd());
            if (!p.WaitForExit(ms)) { try { p.Kill(); } catch { } return "timeout"; }
            string o = (so.Result + " " + se.Result).Trim();
            if (o.Length > 300) o = o.Substring(o.Length - 300);
            return "exit " + p.ExitCode + (o.Length > 0 ? " | " + o.Replace("\r", " ").Replace("\n", " ") : "");
        }
    }

    private static string FinishFirefox(string src, string dir, string tmp, Action<string> log)
    {
        foreach (string n in FirefoxTrim)
        {
            try { string pth = Path.Combine(src, n); if (Directory.Exists(pth)) Directory.Delete(pth, true); else if (File.Exists(pth)) File.Delete(pth); } catch { }
        }
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.Move(src, dir);
        try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
        return dir;
    }

    public static string EnsureFirefox(Action<string> log)
    {
        string dir = Path.Combine(CacheRoot, "firefox-esr-115");
        if (FindFirefoxRoot(dir) == dir) { log("المتصفح المدمج (Firefox ESR 115) موجود جاهز."); return dir; }
        string tmp = dir + ".tmp";
        const string need = "حط ملف Firefox (الزيب أو المثبّت الأصلي Firefox Setup 115 أو المجلد المفكوك) جنب البرنامج أو في مجلد runtimes - البرنامج بيعرفه من محتواه - أو وصّل النت عشان ينزّله لوحده.";
        // 1) a Firefox file the user dropped next to the builder (or in runtimes\\), found by CONTENT not by name:
        //    the joined zip, the original Mozilla installer, loose download parts, or an unpacked folder.
        string detail = "";
        try
        {
            string got = FromDropped(dir, tmp, log, ref detail);
            if (got != null) return got;
        }
        catch (Exception ex) { log("تحذير: فشل قراءة ملف Firefox الجاهز (" + ex.Message + ")."); }
        // 2) download the official installer and unpack it
        Directory.CreateDirectory(CacheRoot);
        string setup = Path.Combine(CacheRoot, "firefox-setup-" + FirefoxVersion + ".exe");
        string url = "https://archive.mozilla.org/pub/firefox/releases/" + FirefoxVersion + "/win32/en-US/Firefox%20Setup%20" + FirefoxVersion + ".exe";
        try
        {
            DownloadAny(new[] { url, "https://ftp.mozilla.org/pub/firefox/releases/" + FirefoxVersion + "/win32/en-US/Firefox%20Setup%20" + FirefoxVersion + ".exe" }, setup, "Firefox ESR 115 (متصفح مدمج)", log);
        }
        catch (Exception ex) { throw new IOException("مقدرتش أجيب Firefox: " + ex.Message + " . " + need); }
        string sha;
        using (System.Security.Cryptography.SHA512 h = System.Security.Cryptography.SHA512.Create())
        using (FileStream fs = File.OpenRead(setup)) sha = BitConverter.ToString(h.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        if (sha != FirefoxSha512) { try { File.Delete(setup); } catch { } throw new IOException("ملف Firefox المنزّل مش مطابق للبصمة الرسمية من Mozilla (اتمسح). جرّب تاني أو استعمل firefox-esr-115.zip. " + need); }
        string viaSetup = ExtractInstaller(setup, dir, tmp, log, ref detail);
        if (viaSetup != null) { try { File.Delete(setup); } catch { } return viaSetup; }
        throw new IOException("فك Firefox معملش firefox.exe." + detail + " . " + need + " (احتمال مانع: أنتي فايروس بيقفل الملفات، أو مفيش مساحة كفاية في " + CacheRoot + ")");
    }

    private static IEnumerable<string> DropDirs()
    {
        List<string> l = new List<string>();
        try
        {
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            foreach (string d in PackDirs()) l.Add(d);
            l.Add(exeDir);
            string up = Path.GetDirectoryName(exeDir); if (!string.IsNullOrEmpty(up)) l.Add(up);
            l.Add(Environment.CurrentDirectory);
        }
        catch { }
        List<string> o = new List<string>();
        foreach (string d in l) { try { string f = Path.GetFullPath(d); if (Directory.Exists(f) && !o.Exists(x => string.Equals(x, f, StringComparison.OrdinalIgnoreCase))) o.Add(f); } catch { } }
        return o;
    }

    private static bool ZipHasFirefox(string zip)
    {
        try
        {
            using (ZipArchive za = ZipFile.OpenRead(zip))
                foreach (ZipArchiveEntry e in za.Entries)
                    if (e.Name.Equals("firefox.exe", StringComparison.OrdinalIgnoreCase) && e.Length > 100000) return true;
        }
        catch { }
        return false;
    }

    private static bool LooksLikeFirefoxInstaller(string exe)
    {
        try
        {
            long len = new FileInfo(exe).Length;
            if (len < 30L * 1024 * 1024 || len > 200L * 1024 * 1024) return false;
            if (Path.GetFileName(exe).ToLowerInvariant().Contains("firefox")) return true;
            System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe);
            return ((v.ProductName ?? "") + (v.FileDescription ?? "") + (v.CompanyName ?? "")).IndexOf("Firefox", StringComparison.OrdinalIgnoreCase) >= 0
                || (v.CompanyName ?? "").IndexOf("Mozilla", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        catch { return false; }
    }

    private static void WarnFirefoxVersion(string root, Action<string> log)
    {
        try
        {
            System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(root, "firefox.exe"));
            log("نسخة Firefox: " + v.FileVersion);
            if (v.FileMajorPart > 115) log("تحذير: Firefox " + v.FileMajorPart + " مش بيشتغل على ويندوز 7. استعمل Firefox ESR 115.");
        }
        catch { }
    }

    // Looks in every drop folder; first match wins. Returns the finished cache dir or null.
    private static string FromDropped(string dir, string tmp, Action<string> log, ref string detail)
    {
        foreach (string d in DropDirs())
        {
            // an unpacked folder (this level, or one level down)
            List<string> subs = new List<string>(); subs.Add(d);
            try { subs.AddRange(Directory.GetDirectories(d)); } catch { }
            foreach (string sd in subs)
            {
                if (sd.StartsWith(CacheRoot, StringComparison.OrdinalIgnoreCase)) continue;
                string root = null;
                try
                {
                    foreach (string c in new[] { sd, Path.Combine(sd, "core"), Path.Combine(sd, "Mozilla Firefox") })
                        if (File.Exists(Path.Combine(c, "firefox.exe")) && (File.Exists(Path.Combine(c, "xul.dll")) || File.Exists(Path.Combine(c, "omni.ja")))) { root = c; break; }
                }
                catch { }
                if (root != null)
                {
                    log("لقيت Firefox مفكوك في " + root + " - هنسخه.");
                    string r = FinishCopy(root, dir, tmp); WarnFirefoxVersion(r, log); return r;
                }
            }
            string[] files; try { files = Directory.GetFiles(d); } catch { continue; }
            // loose parts (Firefox.part.000 ...): join them in order
            List<string> parts = new List<string>();
            foreach (string f in files) { string n = Path.GetFileName(f).ToLowerInvariant(); if (n.Contains("firefox") && System.Text.RegularExpressions.Regex.IsMatch(n, @"\.part\.?\d+$|\.\d{3}$")) parts.Add(f); }
            parts.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                try
                {
                    if (ext == ".zip" && new FileInfo(f).Length > 30L * 1024 * 1024 && ZipHasFirefox(f))
                    {
                        log("لقيت ملف Firefox: " + Path.GetFileName(f) + " - بفكه...");
                        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                        Directory.CreateDirectory(tmp);
                        ZipFile.ExtractToDirectory(f, tmp);
                        string r2 = FindFirefoxRoot(tmp);
                        if (r2 != null) { string r = FinishFirefox(r2, dir, tmp, log); WarnFirefoxVersion(r, log); return r; }
                    }
                    else if (ext == ".exe" && LooksLikeFirefoxInstaller(f))
                    {
                        log("لقيت مثبّت Firefox الأصلي: " + Path.GetFileName(f) + " - بفكه من غير تثبيت...");
                        string r = ExtractInstaller(f, dir, tmp, log, ref detail);
                        if (r != null) { WarnFirefoxVersion(r, log); return r; }
                    }
                }
                catch (Exception ex) { log("تحذير: " + Path.GetFileName(f) + " (" + ex.Message + ")"); }
            }
            if (parts.Count >= 2)
            {
                try
                {
                    string joined = Path.Combine(CacheRoot, "firefox-joined.zip");
                    Directory.CreateDirectory(CacheRoot);
                    log("بجمّع أجزاء Firefox (" + parts.Count + " جزء) تلقائي...");
                    using (FileStream o = new FileStream(joined, FileMode.Create, FileAccess.Write))
                        foreach (string pf in parts) using (FileStream i = File.OpenRead(pf)) i.CopyTo(o, 1048576);
                    if (ZipHasFirefox(joined))
                    {
                        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                        Directory.CreateDirectory(tmp);
                        ZipFile.ExtractToDirectory(joined, tmp);
                        string r2 = FindFirefoxRoot(tmp);
                        try { File.Delete(joined); } catch { }
                        if (r2 != null) { string r = FinishFirefox(r2, dir, tmp, log); WarnFirefoxVersion(r, log); return r; }
                    }
                    else { log("تحذير: أجزاء Firefox اتجمعت بس مش أرشيف سليم (ناقص جزء؟)."); try { File.Delete(joined); } catch { } }
                }
                catch (Exception ex) { log("تحذير: جمع أجزاء Firefox فشل (" + ex.Message + ")"); }
            }
        }
        return null;
    }

    // The Mozilla installer is a 7-Zip self-extractor. 7zr.exe (the small official 7-Zip console tool, from a drop
    // folder or from 7-zip.org) unpacks it; the installer's own /ExtractDir switch is the last try.
    private static string ExtractInstaller(string setup, string dir, string tmp, Action<string> log, ref string detail)
    {
        string z7 = null;
        foreach (string pd in DropDirs()) { string c = Path.Combine(pd, "7zr.exe"); if (File.Exists(c)) { z7 = c; break; } }
        if (z7 == null)
        {
            string c = Path.Combine(CacheRoot, "7zr.exe");
            try { if (!File.Exists(c)) { Directory.CreateDirectory(CacheRoot); DownloadAny(new[] { "https://www.7-zip.org/a/7zr.exe" }, c, "أداة فك 7-Zip (صغيرة)", log); } z7 = c; }
            catch (Exception ex) { detail += " [تنزيل 7zr: " + ex.Message + "]"; }
        }
        if (z7 != null)
        {
            try
            {
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                string res = RunTool(z7, "x -y \"-o" + tmp + "\" \"" + setup + "\"", 240000, log);
                log("7zr: " + res);
                string root = FindFirefoxRoot(tmp);
                if (root != null) return FinishFirefox(root, dir, tmp, log);
                detail += " [7zr: " + res + "]";
            }
            catch (Exception ex) { detail += " [7zr: " + ex.Message + "]"; }
        }
        try
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            string res = RunTool(setup, "/ExtractDir=\"" + tmp + "\"", 180000, log);
            log("ExtractDir: " + res);
            string root = FindFirefoxRoot(tmp);
            if (root != null) return FinishFirefox(root, dir, tmp, log);
            detail += " [ExtractDir: " + res + "]";
        }
        catch (Exception ex) { detail += " [ExtractDir: " + ex.Message + "]"; }
        return null;
    }

    private static string FinishCopy(string root, string dir, string tmp)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        CopyDirRec(root, dir);
        return dir;
    }
    private static void CopyDirRec(string a, string b)
    {
        Directory.CreateDirectory(b);
        foreach (string f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(a)) CopyDirRec(d, Path.Combine(b, Path.GetFileName(d)));
    }

    // CA bundle so PHP curl/https works. Optional: null when it cannot be fetched.
    public static string EnsureCa(Action<string> log)
    {
        string f = Path.Combine(CacheRoot, "cacert.pem");
        if (File.Exists(f)) return f;
        foreach (string d in PackDirs()) { string c = Path.Combine(d, "cacert.pem"); if (File.Exists(c)) return c; }
        try
        {
            Directory.CreateDirectory(CacheRoot);
            Download("https://curl.se/ca/cacert.pem", f, "شهادات HTTPS", log);
            return f;
        }
        catch (Exception ex) { log("تحذير: مقدرتش أنزل شهادات HTTPS (" + ex.Message + ")."); return null; }
    }

    // Downloads from the first mirror that works. Each mirror gets several attempts, and an
    // interrupted file is resumed from where it stopped (HTTP Range), so a slow or flaky
    // connection does not start over. A zip is opened at the end to make sure it is whole.
    public static void DownloadAny(string[] urls, string dest, string label, Action<string> log)
    {
        string lastErr = "";
        for (int m = 0; m < urls.Length; m++)
        {
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                try
                {
                    if (attempt > 1 || m > 0) log("بحاول تاني أنزّل " + label + " (محاولة " + attempt + (urls.Length > 1 ? "، مصدر " + (m + 1) + " من " + urls.Length : "") + ")...");
                    Download(urls[m], dest, label, log);
                    if (dest.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        try { using (ZipArchive z = ZipFile.OpenRead(dest)) { if (z.Entries.Count == 0) throw new InvalidDataException("empty"); } }
                        catch { try { File.Delete(dest); } catch { } throw new IOException("الملف اللي نزل مش كامل."); }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    lastErr = ex.Message;
                    Exception b = ex.InnerException; if (b != null) lastErr += " / " + b.Message;
                    log("تحذير: تحميل " + label + " اتقطع (" + ex.Message + ").");
                    System.Threading.Thread.Sleep(Math.Min(8000, 1500 * attempt));
                }
            }
        }
        throw new IOException("مقدرتش أنزّل " + label + " بعد كذا محاولة ومن كذا مصدر. اتأكد إن النت شغال وإن مفيش فايروول أو برنامج حماية بيمنع البرنامج من الاتصال، أو نزّل الملف بنفسك واختار المجلد الجاهز بدل التحميل التلقائي. آخر خطأ: " + lastErr);
    }

    public static void Download(string url, string dest, string label, Action<string> log)
    {
        try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192; } catch { }
        string part = dest + ".part";
        long have = 0;
        try { if (File.Exists(part)) have = new FileInfo(part).Length; } catch { have = 0; }
        HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url);
        rq.UserAgent = "Shubbak";
        rq.Timeout = 120000;           // waiting for the server to answer (some mirrors are slow to start)
        rq.ReadWriteTimeout = 120000;  // waiting for the next piece of data
        rq.AllowAutoRedirect = true;
        rq.KeepAlive = false;
        try { rq.Proxy = WebRequest.GetSystemWebProxy(); if (rq.Proxy != null) rq.Proxy.Credentials = CredentialCache.DefaultCredentials; } catch { }
        if (have > 0) rq.AddRange((int)have);
        using (HttpWebResponse rs = (HttpWebResponse)rq.GetResponse())
        {
            bool resumed = have > 0 && rs.StatusCode == HttpStatusCode.PartialContent;
            if (!resumed) have = 0;
            long total = rs.ContentLength > 0 ? rs.ContentLength + have : 0;
            using (Stream src = rs.GetResponseStream())
            using (FileStream fs = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write))
            {
                long got = have;
                byte[] buf = new byte[81920];
                DateTime last = DateTime.MinValue;
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    fs.Write(buf, 0, n);
                    got += n;
                    if ((DateTime.UtcNow - last).TotalMilliseconds > 700)
                    {
                        last = DateTime.UtcNow;
                        log("بنزّل " + label + ": " + (got / 1048576) + (total > 0 ? " / " + (total / 1048576) : "") + " ميجا" + (resumed ? " (كمّلت من اللي نزل قبل كده)" : ""));
                    }
                }
                if (total > 0 && got < total) throw new IOException("التحميل وقف قبل ما يخلص (" + (got / 1048576) + " من " + (total / 1048576) + " ميجا).");
            }
        }
        if (File.Exists(dest)) File.Delete(dest);
        File.Move(part, dest);
    }
}
