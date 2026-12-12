using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

internal sealed class BundleSpec
{
    public string Kind = "static";   // static | php
    public string WwwDir;
    public string PhpDir;
    public string MariaDir;          // null = no database server
    public string SqlFile;
    public string DbName = "app";
    public string DbUser = "root";
    public string DbPass = "";
    public string CaFile;
    public string BrowserDir;            // Firefox ESR folder to ship inside the app (Windows 7 / PCs with no browser)
    public bool BundleAssets = true;     // download CDN/Google Fonts files into the bundled copy
    public List<string> AssetNotes = new List<string>();
    public bool RewriteConfig;       // rewrite DB settings inside the bundled COPY
    public List<string> ConfigChanges = new List<string>();
    public string ConfigWarning;
    public string RuntimeWarning;
    public string Id = Guid.NewGuid().ToString("N");
    public string ExtraCfg = "";
    public string ExpiredHtmlPath;
}

// Builds the one-file bundle: launcher exe (with icon/splash) + zip payload + trailer.
internal static class BundleBuilder
{
    private const string Magic = "SHBKPAY1";
    // Fastest keeps builds short; NoCompression would be quicker still but makes the EXE much bigger.
    public static CompressionLevel Level = CompressionLevel.Fastest;
    // (bytes done, bytes total) while the payload is written; used for the progress bar and time left.
    public static Action<long, long> Progress;
    private static long totalBytes, doneBytes;
    // Files that must never be packed: the output itself, its temp files, a Setup next to it (matters when the output is saved inside the site folder).
    private static System.Collections.Generic.HashSet<string> excluded = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static bool IsExcluded(string fullPath)
    {
        try
        {
            string f = Path.GetFullPath(fullPath);
            if (excluded.Contains(f)) return true;
            string n = Path.GetFileName(f).ToLowerInvariant();
            if (n.EndsWith(".payload.tmp") || n.EndsWith(".app.tmp")) return true;
            if (n.EndsWith(".exe")) // an earlier Shubbak build (it carries the payload marker at its end)
            {
                using (FileStream fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length > 16)
                    {
                        fs.Seek(-8, SeekOrigin.End); byte[] t = new byte[8]; int g = 0; while (g < 8) { int r = fs.Read(t, g, 8 - g); if (r <= 0) break; g += r; }
                        if (g == 8 && Encoding.ASCII.GetString(t) == Magic) return true;
                    }
                }
            }
        }
        catch { }
        return false;
    }
    private static DateTime lastReport;

    private static long CountDir(string dir, Func<string, bool> skip)
    {
        long n = 0;
        try
        {
            string baseFull = Path.GetFullPath(dir).TrimEnd('\\', '/');
            foreach (string f in Directory.GetFiles(baseFull, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(baseFull.Length).TrimStart('\\', '/');
                if (skip != null && skip(rel)) continue;
                if (IsExcluded(f)) continue;
                try { n += new FileInfo(f).Length; } catch { }
            }
        }
        catch { }
        return n;
    }

    private static void Report(long add, bool force)
    {
        doneBytes += add;
        Action<long, long> cb = Progress;
        if (cb == null) return;
        DateTime now = DateTime.UtcNow;
        if (!force && (now - lastReport).TotalMilliseconds < 250) return;
        lastReport = now;
        try { cb(doneBytes, totalBytes); } catch { }
    }
    private static readonly string[] Stored = { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".zip", ".mp4", ".webm", ".mp3", ".woff2", ".7z", ".rar", ".gz" };

    public static void Build(byte[] launcher, BundleSpec s, string phone, string credit, byte[] ico, string outPath,
        string splashMode, int secs, byte[] splashImage, Action<string> log)
    {
        if (s.WwwDir == null || !Directory.Exists(s.WwwDir)) throw new IOException("مجلد الموقع مش موجود.");
        if (s.Kind == "php" && (s.PhpDir == null || !File.Exists(Path.Combine(s.PhpDir, "php.exe")))) throw new IOException("PHP مش جاهز.");
        string mode = splashMode == "imag" ? "imag" : "logo";

        excluded.Clear();
        try
        {
            string of = Path.GetFullPath(outPath);
            excluded.Add(of); excluded.Add(of + ".payload.tmp"); excluded.Add(of + ".app.tmp");
            excluded.Add(Path.Combine(Path.GetDirectoryName(of), Path.GetFileNameWithoutExtension(of) + "-Setup.exe"));
        }
        catch { }
        totalBytes = CountDir(s.WwwDir, null); doneBytes = 0;
        if (s.BrowserDir != null) totalBytes += CountDir(s.BrowserDir, null);
        if (s.Kind == "php") { totalBytes += CountDir(s.PhpDir, PhpSkip); if (s.MariaDir != null) totalBytes += CountDir(s.MariaDir, MariaSkip); }
        if (totalBytes < 1) totalBytes = 1;
        log("بجهز ملف التشغيل والأيقونة ومعلومات الإصدار...");
        BuildCore.Generate(launcher, "bundle://local", phone, credit, ico, outPath, mode, secs, "", splashImage,
            AppTitle(s));
        log("إصدار الملف: " + VersionRes.LastReport);

        // The payload zip goes to a seekable temp file first (ZipArchive needs that on every .NET version), then onto the EXE.
        string tmpZip = Path.Combine(Path.GetTempPath(), "shubbak-" + Guid.NewGuid().ToString("N") + ".payload.tmp");
        try
        {
            using (FileStream zf = new FileStream(tmpZip, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1048576))
            using (ZipArchive zip = new ZipArchive(zf, ZipArchiveMode.Create, true))
            {
                string cfg = "id=" + s.Id + "\r\n" + (s.ExtraCfg ?? "") + "kind=" + s.Kind + "\r\ndb=" + (s.MariaDir != null ? "maria" : "none") +
                    "\r\ndbname=" + s.DbName + "\r\ndbuser=" + s.DbUser + "\r\ndbpass=" + s.DbPass + "\r\n";
                AddText(zip, "shubbak.cfg", cfg);
                if (s.ExpiredHtmlPath != null && File.Exists(s.ExpiredHtmlPath)) AddFile(zip, s.ExpiredHtmlPath, "expired.html");
                log("بضيف ملفات الموقع...");
                ConfigRewriter rw = (s.Kind == "php" && s.RewriteConfig) ? new ConfigRewriter(s.DbName, s.DbUser, s.DbPass) : null;
                AssetBundler ab = s.BundleAssets ? new AssetBundler() : null;
                AddDir(zip, s.WwwDir, "www", null, rw, ab);
                if (ab != null)
                {
                    foreach (KeyValuePair<string, byte[]> kv in ab.Files)
                    {
                        ZipArchiveEntry ae = zip.CreateEntry("www/_shubbak_assets/" + kv.Key, Level);
                        using (Stream zs = ae.Open()) zs.Write(kv.Value, 0, kv.Value.Length);
                    }
                    if (ab.Rewritten > 0 || ab.Failed > 0)
                        log("ملفات من الإنترنت: نزّلت " + ab.Rewritten + " وعدّلت " + ab.FilesChanged + " ملف عشان يشتغل من غير نت" + (ab.Failed > 0 ? " (فشل " + ab.Failed + ")" : "") + ".");
                    foreach (string n in ab.Notes) log("  " + n);
                    s.AssetNotes.AddRange(ab.Notes);
                    foreach (string n in AssetBundler.CompatNotes(s.WwwDir)) { log("تنبيه توافق: " + n); s.AssetNotes.Add(n); }
                }
                if (s.BrowserDir != null) { log("بضيف المتصفح المدمج (Firefox)..."); AddDir(zip, s.BrowserDir, "firefox", null, null); }
                if (rw != null)
                {
                    s.ConfigChanges.AddRange(rw.Changes);
                    if (rw.Changes.Count == 0)
                    {
                        // Building here would ship a copy that still points at the developer's database.
                        // Stop instead of producing something that looks fine and silently fails on the customer's PC.
                        throw new IOException("مش لاقي إعدادات قاعدة البيانات في ملفات المشروع، فمش هبني نسخة تشاور على قاعدة غلط. لازم ملف الإعدادات يكون فيه اسم القاعدة واليوزر والباسورد (define أو $متغير أو 'key' => 'value' أو .env) وتكتبهم في شبّاك بنفس الأسماء.");
                    }
                    if (!rw.ChangedName)
                    {
                        throw new IOException("لقيت اليوزر والباسورد بس مش لاقي اسم القاعدة في ملفات المشروع، فمش هبني نسخة ممكن تفتح قاعدة غلط. اكتب اسم القاعدة في ملف الإعدادات بنفس الشكل اللي مكتوب بيه الباقي وجرّب تاني.");
                    }
                }
                if (s.Kind == "php")
                {
                    log("بضيف PHP...");
                    AddDir(zip, s.PhpDir, "php", PhpSkip, null);
                    AddRuntimeDlls(zip, s);
                    if (s.CaFile != null && File.Exists(s.CaFile)) AddFile(zip, s.CaFile, "ca/cacert.pem");
                    if (s.MariaDir != null)
                    {
                        log("بضيف MariaDB...");
                        AddDir(zip, s.MariaDir, "maria", MariaSkip, null);
                        if (s.SqlFile != null && File.Exists(s.SqlFile)) AddFile(zip, s.SqlFile, "db/import.sql");
                    }
                }
            }
            Report(0, true);
            log("بكتب الملف النهائي...");
            long zipLen = new FileInfo(tmpZip).Length;
            using (FileStream exe = new FileStream(outPath, FileMode.Append, FileAccess.Write))
            using (FileStream zf = new FileStream(tmpZip, FileMode.Open, FileAccess.Read))
            {
                zf.CopyTo(exe, 1048576);
                exe.Write(BitConverter.GetBytes(zipLen), 0, 8);
                byte[] m = Encoding.ASCII.GetBytes(Magic);
                exe.Write(m, 0, m.Length);
            }
        }
        catch { try { File.Delete(outPath); } catch { } throw; }
        finally
        {
            try { File.Delete(tmpZip); } catch { }
        }
    }

    private static string AppTitle(BundleSpec s)
    {
        try
        {
            string name = new DirectoryInfo(s.WwwDir).Name;
            if (!string.IsNullOrEmpty(name)) return name;
        }
        catch { }
        return "Shubbak App";
    }

    private static bool PhpSkip(string rel)
    {
        string r = rel.Replace('\\', '/').ToLowerInvariant();
        if (r.StartsWith("dev/") || r.StartsWith("extras/") || r.StartsWith("sapi/")) return true;
        if (r.EndsWith(".pdb") || r.EndsWith(".phar") || r.EndsWith(".bat")) return true;
        if (r == "php-cgi.exe" || r == "phpdbg.exe" || r == "deplister.exe" || r == "php-win.exe" || r == "news.txt" || r == "readme.md") return true;
        if (r.EndsWith("php-cgi.exe") || r.EndsWith("phpdbg.exe")) return true;
        return false;
    }

    private static bool MariaSkip(string rel)
    {
        string r = rel.Replace('\\', '/').ToLowerInvariant();
        if (r.StartsWith("bin/"))
        {
            string name = r.Substring(4);
            if (name.Contains("/")) return true;
            if (name.EndsWith(".dll")) return false;
            return !(name == "mysqld.exe" || name == "mariadbd.exe" || name == "mariadb.exe" || name == "mysql.exe");
        }
        if (r.StartsWith("share/")) return r.EndsWith(".jar");
        return true;
    }

    // PHP needs the VC++ runtime next to it; take it from MariaDB's bin or System32.
    private static void AddRuntimeDlls(ZipArchive zip, BundleSpec s)
    {
        string[] names = { "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll" };
        string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
        foreach (string n in names)
        {
            if (File.Exists(Path.Combine(s.PhpDir, n))) continue;
            string src = null;
            if (s.MariaDir != null && File.Exists(Path.Combine(s.MariaDir, "bin", n))) src = Path.Combine(s.MariaDir, "bin", n);
            else if (File.Exists(Path.Combine(sys, n))) src = Path.Combine(sys, n);
            if (src != null && src.StartsWith(sys, StringComparison.OrdinalIgnoreCase) && !VcRuntimeNewEnough(src))
            {
                s.RuntimeWarning = "مكتبة VC++ في جهازك (" + n + ") أقدم من اللي PHP 8 محتاجها (14.29+) فمش هتتحط في البرنامج. نزّل vc_redist.x64.exe من مايكروسوفت وثبّته هنا، أو حط الملفات vcruntime140.dll / vcruntime140_1.dll / msvcp140.dll جوه مجلد PHP وابني تاني. من غيرها PHP ممكن مايشتغلش على جهاز العميل.";
                continue;
            }
            if (src != null) AddFile(zip, src, "php/" + n);
        }
    }

    private static bool VcRuntimeNewEnough(string path)
    {
        try
        {
            System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            return v.FileMajorPart > 14 || (v.FileMajorPart == 14 && v.FileMinorPart >= 29);
        }
        catch { return true; }
    }

    private static void AddText(ZipArchive zip, string name, string text)
    {
        ZipArchiveEntry e = zip.CreateEntry(name, Level);
        using (Stream s = e.Open())
        {
            byte[] b = new UTF8Encoding(false).GetBytes(text);
            s.Write(b, 0, b.Length);
        }
    }

    private static void AddFile(ZipArchive zip, string path, string entryName)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        CompressionLevel lvl = Array.IndexOf(Stored, ext) >= 0 ? CompressionLevel.NoCompression : Level;
        ZipArchiveEntry e = zip.CreateEntry(entryName, lvl);
        try { e.LastWriteTime = File.GetLastWriteTime(path); } catch { }
        using (Stream o = e.Open())
        using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            byte[] buf = new byte[262144]; int n;
            while ((n = f.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, n); Report(n, false); }
        }
    }

    private static void AddDir(ZipArchive zip, string dir, string prefix, Func<string, bool> skip, ConfigRewriter rw, AssetBundler ab = null)
    {
        string baseFull = Path.GetFullPath(dir).TrimEnd('\\', '/');
        foreach (string f in Directory.GetFiles(baseFull, "*", SearchOption.AllDirectories))
        {
            string rel = f.Substring(baseFull.Length).TrimStart('\\', '/');
            if (skip != null && skip(rel)) continue;
            if (IsExcluded(f)) continue;
            if (rw != null || ab != null)
            {
                byte[] nb = null;
                try { byte[] raw; using (FileStream rf = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { raw = new byte[rf.Length]; int got = 0; while (got < raw.Length) { int r = rf.Read(raw, got, raw.Length - got); if (r <= 0) break; got += r; } } nb = rw != null ? rw.Process(rel, raw) : null; byte[] n2 = ab != null ? ab.Process(rel, nb ?? raw) : null; if (n2 != null) nb = n2; } catch { nb = null; }
                if (nb != null)
                {
                    ZipArchiveEntry ze = zip.CreateEntry(prefix + "/" + rel.Replace('\\', '/'), Level);
                    using (Stream zs = ze.Open()) zs.Write(nb, 0, nb.Length);
                    Report(nb.Length, false);
                    continue;
                }
            }
            AddFile(zip, f, prefix + "/" + rel.Replace('\\', '/'));
        }
    }
}


internal static class SetupBuilder
{
    // setupStub = SetupApp.exe bytes. Output = stub + [app exe][meta][metaLen][exeLen][magic].
    public static void Make(byte[] setupStub, string appExe, string outPath, string name, string id, string version, string credit,
        bool desktop, bool startMenu, bool uninstaller, byte[] ico)
    {
        if (true)
        {
            string tmp = outPath + ".stub.tmp";
            try { File.WriteAllBytes(tmp, setupStub); if (ico != null) BuildCore.ReplaceIcon(tmp, ico); VersionRes.Apply(tmp, name + " Setup", name, "Code & Pixel", "\u00a9 " + DateTime.Now.Year + " " + credit, Path.GetFileName(outPath), version); setupStub = File.ReadAllBytes(tmp); }
            catch { }
            finally { try { File.Delete(tmp); } catch { } }
        }
        string meta = "name=" + name + "\nid=" + id + "\nversion=" + version + "\ncredit=" + credit + "\ndesktop=" + (desktop ? "1" : "0") +
            "\nstartmenu=" + (startMenu ? "1" : "0") + "\nuninstaller=" + (uninstaller ? "1" : "0") + "\n";
        byte[] mb = System.Text.Encoding.UTF8.GetBytes(meta);
        long exeLen = new FileInfo(appExe).Length;
        using (FileStream o = new FileStream(outPath, FileMode.Create, FileAccess.Write))
        {
            o.Write(setupStub, 0, setupStub.Length);
            using (FileStream a = new FileStream(appExe, FileMode.Open, FileAccess.Read)) a.CopyTo(o, 1048576);
            o.Write(mb, 0, mb.Length);
            o.Write(BitConverter.GetBytes(mb.Length), 0, 4);
            o.Write(BitConverter.GetBytes(exeLen), 0, 8);
            byte[] m = System.Text.Encoding.ASCII.GetBytes("SHBKSETUP1"); o.Write(m, 0, m.Length);
        }
    }
}

