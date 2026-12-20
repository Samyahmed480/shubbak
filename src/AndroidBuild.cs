using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;

public class AndroidJob
{
    public string Kind;                 // php | static | link
    public string Folder, Url, SqlPath, DbName;   // SqlPath/DbName optional overrides (php)
    public string Name, Package, VersionName = "1.0"; public int VersionCode = 1;
    public string IconPath;
    public string LicenseJson;          // assets/license.json the phone reads before opening
    public byte[] QrPng;                // assets/welcome-qr.png (trial welcome card)
    public bool Apk = true, Aab = true;
    public List<string> Abis;           // null = all in template
    public string TemplateDir, OutDir, KeyDir;   // templates: php.apk php.aab static.apk ... ; KeyDir defaults to OutDir
    public bool BundleAssets = true, SkipUploads = false;   // SkipUploads: leave out uploads/ (big user files)
    public bool KeyReused; public long ProjectBytes, UploadsBytes; public string BaseName, DbUser, DbHostCfg; public bool DbTcp;             // output file base name
    // results
    public string ApkPath, AabPath, KeyBase, DbUsed, SqlUsed;
    public List<string> Notes = new List<string>();
}

public static class AndroidBuilder
{
    static readonly string[] SkipDirs = { ".git", ".svn", "node_modules", "backups", "New folder", "__MACOSX" };

    static bool Skip(string rel)
    {
        string r = rel.Replace('\\', '/');
        foreach (string d in SkipDirs) if (r == d || r.StartsWith(d + "/")) return true;
        string n = Path.GetFileName(r).ToLowerInvariant();
        return n == "thumbs.db" || n == ".ds_store";
    }

    static string DetectDb(string sql)
    {
        if (sql == null) return null;
        Match m = Regex.Match(sql, @"CREATE\s+DATABASE\s+(?:IF\s+NOT\s+EXISTS\s+)?`?([A-Za-z0-9_\$]+)`?", RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(sql, @"^\s*USE\s+`?([A-Za-z0-9_\$]+)`?\s*;", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(sql, @"(?:INSERT\s+INTO|CREATE\s+TABLE(?:\s+IF\s+NOT\s+EXISTS)?)\s+`([A-Za-z0-9_\$]+)`\.`", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

        public class DbCfg { public string Name, User = "root", Pass = "", Host = "localhost", Port = ""; public bool Found; }

    static string First(string t, params string[] pats)
    {
        foreach (string p in pats) { Match m = Regex.Match(t, p, RegexOptions.IgnoreCase); if (m.Success && !m.Groups[1].Value.StartsWith("%")) return m.Groups[1].Value; }
        return null;
    }

    // What the project's own config expects: database, user, password, host. Looks in the config file that names the database.
    static DbCfg ConfigDb(Dictionary<string, byte[]> files)
    {
        const string Q = @"[""']";
        string[] namePats = {
            Q + @"(?:dbname|db_name|database)" + Q + @"\s*=>\s*" + Q + @"([A-Za-z0-9_]+)" + Q, @"DB_NAME" + Q + @"?\s*[,=:]\s*" + Q + @"([A-Za-z0-9_]+)" + Q, @"DB_DATABASE\s*=\s*[""']?([A-Za-z0-9_]+)",
            @"\bdbname=([A-Za-z0-9_]+)", @"\$(?:db|database|dbname|db_name|dbName)\s*=\s*" + Q + @"([A-Za-z0-9_]+)" + Q,
            @"new\s+mysqli\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([A-Za-z0-9_]+)" + Q,
            @"mysqli_connect\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([A-Za-z0-9_]+)" + Q };
        string[] userPats = {
            @"new\s+PDO\s*\(\s*[^,]+,\s*" + Q + @"([^""']*)" + Q + @"\s*,", @"new\s+mysqli\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([^""']*)" + Q + @"\s*,",
            @"mysqli_connect\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([^""']*)" + Q + @"\s*,",
            Q + @"(?:username|user|db_user|dbuser)" + Q + @"\s*=>\s*" + Q + @"([^""']*)" + Q, @"DB_(?:USER|USERNAME)" + Q + @"?\s*[,=:]\s*" + Q + @"([^""']*)" + Q, @"DB_(?:USER|USERNAME)\s*=\s*([^\s""']+)",
            @"\$(?:db_?user|db_?username|dbuser|username|user)\s*=\s*" + Q + @"([^""']*)" + Q };
        string[] passPats = {
            @"new\s+PDO\s*\(\s*[^,]+,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([^""']*)" + Q, @"new\s+mysqli\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([^""']*)" + Q,
            @"mysqli_connect\s*\(\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"[^""']*" + Q + @"\s*,\s*" + Q + @"([^""']*)" + Q,
            Q + @"(?:password|pass|passwd|pwd|db_pass|dbpass)" + Q + @"\s*=>\s*" + Q + @"([^""']*)" + Q, @"DB_(?:PASS|PASSWORD|PWD)" + Q + @"?\s*[,=:]\s*" + Q + @"([^""']*)" + Q, @"DB_(?:PASS|PASSWORD)\s*=\s*([^\s""']+)",
            @"\$(?:db_?pass|db_?password|dbpass|dbpassword|password|pass|pwd)\s*=\s*" + Q + @"([^""']*)" + Q };
        string[] hostPats = { @"\bhost=([A-Za-z0-9_.\-]+)", Q + @"host" + Q + @"\s*=>\s*" + Q + @"([^""']+)" + Q, @"DB_HOST" + Q + @"?\s*[,=:]\s*" + Q + @"([^""']+)" + Q, @"DB_HOST\s*=\s*([^\s""']+)",
            @"\$(?:db_?host|host|servername|server)\s*=\s*" + Q + @"([^""']+)" + Q, @"new\s+mysqli\s*\(\s*" + Q + @"([^""']+)" + Q, @"mysqli_connect\s*\(\s*" + Q + @"([^""']+)" + Q };
        var cfg = new DbCfg(); int seen = 0;
        foreach (var kv in files)
        {
            string r = kv.Key.ToLowerInvariant();
            if (r.Split('/').Length > 3 || r.StartsWith("vendor/") || r.StartsWith("_shubbak_assets/")) continue;
            if (!(r.EndsWith(".php") || r.EndsWith(".env") || r.EndsWith(".ini")) || kv.Value.Length > 300000) continue;
            if (seen++ > 400) break;
            string t = Encoding.UTF8.GetString(kv.Value);
            string n = First(t, namePats);
            if (n == null) continue;
            cfg.Found = true; cfg.Name = n;
            string u = First(t, userPats); if (u != null && u.Length > 0) cfg.User = u;
            string p = First(t, passPats); if (p != null) cfg.Pass = p;
            string h = First(t, hostPats); if (h != null) cfg.Host = h;
            Match pm = Regex.Match(t, @"(?:port=|[""']port[""']\s*=>\s*[""']?|DB_PORT[""']?\s*[,=:]\s*[""']?)(\d{2,5})", RegexOptions.IgnoreCase); if (pm.Success) cfg.Port = pm.Groups[1].Value;
            return cfg;
        }
        return cfg;
    }

    static string Sanitize(string s)
    {
        s = Regex.Replace(s ?? "", @"[^A-Za-z0-9_]", "_");
        return s.Length == 0 ? "app" : s;
    }

    static string Slug(string pkg, string ver) { return Regex.Replace(pkg.Substring(pkg.LastIndexOf('.') + 1), @"[^A-Za-z0-9_.-]", "") + "-" + ver; }

    // template file, or the same file joined from name.part01, name.part02 ... (big templates are shipped in parts under 25 MB)
    public static string FindTemplate(string dir, string kind, string ext, string cacheDir)
    {
        string f = Path.Combine(dir, kind + ext);
        if (File.Exists(f)) return f;
        string p1 = f + ".part01";
        if (!File.Exists(p1)) return null;
        Directory.CreateDirectory(cacheDir);
        string joined = Path.Combine(cacheDir, kind + ext);
        long want = 0; var parts = new List<string>();
        for (int i = 1; File.Exists(f + ".part" + i.ToString("00")); i++) { parts.Add(f + ".part" + i.ToString("00")); want += new FileInfo(parts[parts.Count - 1]).Length; }
        if (File.Exists(joined) && new FileInfo(joined).Length == want) return joined;
        using (var o = new FileStream(joined, FileMode.Create, FileAccess.Write))
            foreach (string pp in parts) using (var i2 = new FileStream(pp, FileMode.Open, FileAccess.Read)) i2.CopyTo(o, 1048576);
        return joined;
    }

    public static string SuggestPackage(string name)
    {
        string s = Regex.Replace((name ?? "").ToLowerInvariant(), @"[^a-z0-9]", "");
        if (s.Length < 3 || !char.IsLetter(s[0]))
        {
            // Arabic (or short) names: a stable id from the name, so two different apps never share one package ID
            uint h = 2166136261; foreach (char c in (name ?? "").Trim()) { h ^= c; h *= 16777619; }
            s = "app" + h.ToString("x8").Substring(0, 6);
        }
        if (s.Length > 24) s = s.Substring(0, 24);
        return "com.shubbak." + s;
    }

    public static bool ValidPackage(string p) { return p != null && Regex.IsMatch(p, @"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$"); }

    // reads folder -> processed files (CDN assets bundled) as relative path -> bytes
    static Dictionary<string, byte[]> ReadProject(AndroidJob j, Action<string> log, out AssetBundler ab)
    {
        ab = j.BundleAssets ? new AssetBundler() : null;
        // a folder that only holds one sub-folder (zip extracted into a wrapper): use the inner one
        for (int d = 0; d < 3; d++)
        {
            string[] fs = Directory.GetFiles(j.Folder), ds = Directory.GetDirectories(j.Folder);
            if (fs.Length == 0 && ds.Length == 1) { j.Folder = ds[0]; log("Using inner folder: " + Path.GetFileName(ds[0])); } else break;
        }
        var res = new Dictionary<string, byte[]>();
        string root = Path.GetFullPath(j.Folder).TrimEnd('\\', '/');
        foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            string rel = f.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
            if (Skip(rel) || (j.SkipUploads && (rel.StartsWith("uploads/") || rel.StartsWith("upload/")))) continue;
            byte[] raw = File.ReadAllBytes(f);
            if (ab != null) { byte[] nb = ab.Process(rel, raw); if (nb != null) raw = nb; }
            res[rel] = raw; j.ProjectBytes += raw.Length;
            if (rel.StartsWith("uploads/") || rel.StartsWith("upload/")) j.UploadsBytes += raw.Length;
        }
        if (j.UploadsBytes > 20L * 1048576) { string m = "The uploads folder is " + (j.UploadsBytes / 1048576) + " MB and goes inside the app. Tick \"skip uploads\" if the customer does not need those files."; log(m); j.Notes.Add(m); }
        if (ab != null)
        {
            foreach (var kv in ab.Files) res["_shubbak_assets/" + kv.Key] = kv.Value;
            if (ab.Rewritten > 0 || ab.Failed > 0)
                log("CDN: downloaded " + ab.Rewritten + ", edited " + ab.FilesChanged + " files" + (ab.Failed > 0 ? ", FAILED " + ab.Failed : ""));
            foreach (string n in ab.Notes) { log("  " + n); j.Notes.Add(n); }
        }
        return res;
    }

    static byte[] ZipOf(Dictionary<string, byte[]> files)
    {
        using (var ms = new MemoryStream())
        {
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                foreach (var kv in files)
                {
                    var e = z.CreateEntry(kv.Key, CompressionLevel.Optimal);
                    using (var s = e.Open()) s.Write(kv.Value, 0, kv.Value.Length);
                }
            return ms.ToArray();
        }
    }

    static Func<int, byte[]> IconFn(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var src = Image.FromFile(path);
        return sz =>
        {
            using (var bm = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bm)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.HighQuality; g.DrawImage(src, 0, 0, sz, sz); }
                using (var ms = new MemoryStream()) { bm.Save(ms, ImageFormat.Png); return ms.ToArray(); }
            }
        };
    }

    public static string KeysDir()
    {
        string b = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrEmpty(b)) b = Path.GetTempPath();
        return Path.Combine(b, "Shubbak", "keys");
    }

    static string VerFile() { return Path.Combine(KeysDir(), "versions.txt"); }

    static int LastCode(string pkg)
    {
        try { foreach (string l in File.ReadAllLines(VerFile())) { int i = l.IndexOf('='); int v; if (i > 0 && l.Substring(0, i) == pkg && int.TryParse(l.Substring(i + 1), out v)) return v; } } catch { }
        return 0;
    }

    static void SaveCode(string pkg, int code)
    {
        try
        {
            Directory.CreateDirectory(KeysDir()); var keep = new List<string>();
            if (File.Exists(VerFile())) foreach (string l in File.ReadAllLines(VerFile())) if (!l.StartsWith(pkg + "=")) keep.Add(l);
            keep.Add(pkg + "=" + code); File.WriteAllLines(VerFile(), keep.ToArray());
        }
        catch { }
    }

    public static string CacheDir()
    {
        string b = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrEmpty(b)) b = Path.GetTempPath();
        return Path.Combine(b, "Shubbak", "android-templates-v2");
    }

    // Big PHP templates (PHP + MariaDB for every phone type) live on Drive as parts under 25 MB: name -> {file id, size}
    static readonly string[][] Parts = {
        new[] { "php.apk.part01", "1KME3CBl3X4dPj5F_e1c9SeozWnJRsdvr", "20000000" }, new[] { "php.apk.part02", "1MTv8J-zzXKS7G0PwxgRDtQ8rjazcpiuE", "20000000" },
        new[] { "php.apk.part03", "1F7l3fskfrd2abI9mda5bRPBmpYLtUAIA", "20000000" }, new[] { "php.apk.part04", "1L0yox4LjPkq4Q49shds1ciin_gBYcNeI", "9191907" },
        new[] { "php.aab.part01", "1gcnGG50pw7JK5emMpzcna9MACt3ga_K8", "20000000" }, new[] { "php.aab.part02", "1ooC5l70IE7l6avq28lGJ4JMq_ipxtjXH", "20000000" },
        new[] { "php.aab.part03", "1FyF9ZWgqbgCopPMHtQU85iw6HxmrKfD2", "20000000" }, new[] { "php.aab.part04", "1QEyWX-feo2xTvoP32xm3DYTcQRXE0KXI", "9195320" } };

    static void Download(string id, string dest, long size, Action<string> log)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
        string url = "https://drive.usercontent.google.com/download?id=" + id + "&export=download&confirm=t";
        string err = "";
        for (int a = 0; a < 4; a++)
        {
            try
            {
                HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url); rq.UserAgent = "Mozilla/5.0"; rq.Timeout = 60000; rq.ReadWriteTimeout = 60000;
                using (WebResponse rs = rq.GetResponse())
                using (Stream i = rs.GetResponseStream())
                using (FileStream o = new FileStream(dest + ".tmp", FileMode.Create, FileAccess.Write))
                    i.CopyTo(o, 262144);
                if (new FileInfo(dest + ".tmp").Length != size) throw new Exception("wrong size");
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(dest + ".tmp", dest); return;
            }
            catch (Exception ex) { err = ex.Message; System.Threading.Thread.Sleep(1500 * (a + 1)); }
        }
        throw new Exception("Could not download the Android template (" + err + "). Check the internet, or put the android-templates folder next to the program.");
    }

    // A real template is a zip of at least a few KB. A build made without android/embed
    // embeds a tiny placeholder instead, and using it shadowed every other source (that is
    // what produced the "not a zip" error), so anything that small counts as absent.
    const int MinTemplateBytes = 1024;

    static bool LooksLikeZip(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length < MinTemplateBytes) return false;
            using (FileStream f = File.OpenRead(path))
            {
                int a = f.ReadByte(), b = f.ReadByte(), c = f.ReadByte(), d = f.ReadByte();
                return a == 'P' && b == 'K' && c == 3 && d == 4;
            }
        }
        catch { return false; }
    }

    static string EmbeddedTemplate(string name, string cache)
    {
        var asm = System.Reflection.Assembly.GetExecutingAssembly();
        using (Stream st = asm.GetManifestResourceStream("tpl." + name))
        {
            if (st == null || st.Length < MinTemplateBytes) return null;
            Directory.CreateDirectory(cache);
            string f = Path.Combine(cache, name);
            if (!File.Exists(f) || new FileInfo(f).Length != st.Length) using (var o = File.Create(f)) st.CopyTo(o, 65536);
            return f;
        }
    }

    // 1) the folder the user picked / sits next to the exe  2) built into the exe (link, static)  3) saved from an earlier download  4) download the parts once
    static string Tpl(AndroidJob j, string k, string ext, Action<string> log)
    {
        string cache = CacheDir();
        if (!string.IsNullOrEmpty(j.TemplateDir) && Directory.Exists(j.TemplateDir))
        {
            string t = FindTemplate(j.TemplateDir, k, ext, Path.Combine(cache, "joined"));
            if (t != null) { if (LooksLikeZip(t)) return t; log("القالب في المجلد المختار مش ملف APK صالح: " + t); }
        }
        string e = EmbeddedTemplate(k + ext, cache);
        if (e != null) { if (LooksLikeZip(e)) return e; log("القالب المدمج في البرنامج مش صالح، بجرّب مكان تاني: " + Path.GetFileName(e)); }
        string c = FindTemplate(cache, k, ext, Path.Combine(cache, "joined"));
        if (c != null) { if (LooksLikeZip(c)) return c; log("القالب المحفوظ مش صالح: " + c); }
        Directory.CreateDirectory(cache);
        log("Downloading the " + k + ext + " template once (about 69 MB)...");
        foreach (string[] p in Parts)
            if (p[0].StartsWith(k + ext + ".part"))
            {
                string dest = Path.Combine(cache, p[0]);
                if (File.Exists(dest) && new FileInfo(dest).Length == long.Parse(p[2])) continue;
                log("  " + p[0]); Download(p[1], dest, long.Parse(p[2]), log);
            }
        c = FindTemplate(cache, k, ext, Path.Combine(cache, "joined"));
        if (c == null || !LooksLikeZip(c))
            throw new Exception("قالب " + k + ext + " مش موجود أو مش ملف APK صالح. حط " + k + ext + " في مجلد واختاره في خانة القوالب، أو ولّده بـ android/gen.py. (Template missing: " + k + ext + ")");
        return c;
    }

    public static void Run(AndroidJob j, Action<string> log)
    {
        if (!ValidPackage(j.Package)) throw new Exception("Package ID is not valid (example: com.company.app)");
        if (string.IsNullOrWhiteSpace(j.Name)) throw new Exception("App name is empty");
        if (!j.Apk && !j.Aab) throw new Exception("Pick APK or AAB");
        Directory.CreateDirectory(j.OutDir);
        var o = new AndroidOpts { Package = j.Package, Name = j.Name, VersionName = j.VersionName, VersionCode = j.VersionCode, IconPng = IconFn(j.IconPath), Abis = j.Abis };
        if (!string.IsNullOrEmpty(j.LicenseJson))
        {
            o.Payload["license.json"] = new UTF8Encoding(false).GetBytes(j.LicenseJson);
            o.RemovePrefixes.Add("license.json");
        }
        if (j.QrPng != null && j.QrPng.Length > 0)
        {
            o.Payload["welcome-qr.png"] = j.QrPng;
            o.RemovePrefixes.Add("welcome-qr.png");
        }
        string k = j.Kind;
        if (k == "link")
        {
            if (!Regex.IsMatch(j.Url ?? "", @"^https?://", RegexOptions.IgnoreCase)) throw new Exception("Link must start with http:// or https://");
            o.Payload["url.txt"] = new UTF8Encoding(false).GetBytes(j.Url.Trim());
            o.RemovePrefixes.Add("url.txt");
        }
        else
        {
            if (string.IsNullOrEmpty(j.Folder) || !Directory.Exists(j.Folder)) throw new Exception("Project folder not found");
            AssetBundler ab; var files = ReadProject(j, log, out ab);
            if (k == "static")
            {
                if (!files.ContainsKey("index.html") && !files.ContainsKey("index.htm")) throw new Exception("No index.html in the folder");
                foreach (var kv in files) o.Payload["site/" + kv.Key] = kv.Value;
                o.RemovePrefixes.Add("site/");
            }
            else
            {
                string sqlRel = null, scanDb = null; byte[] sql = null;
                if (!string.IsNullOrEmpty(j.SqlPath)) sql = File.ReadAllBytes(j.SqlPath);
                else
                {
                    SiteScan sc = SiteScanner.Scan(j.Folder);
                    if (!string.IsNullOrEmpty(sc.SqlRel)) { sqlRel = sc.SqlRel.Replace('\\', '/'); sql = File.ReadAllBytes(Path.Combine(j.Folder, sqlRel.Replace('/', Path.DirectorySeparatorChar))); }
                    scanDb = sc.DbName;
                }
                if (sql == null) { sql = new byte[0]; j.Notes.Add("No .sql dump found: the app will start with an empty database."); }
                if (sqlRel != null) files.Remove(sqlRel);
                DbCfg cfg = ConfigDb(files);
                string txt = null; try { txt = new UTF8Encoding(false, true).GetString(sql); } catch { }
                string db = !string.IsNullOrEmpty(j.DbName) ? j.DbName : (DetectDb(txt) ?? cfg.Name ?? (Regex.IsMatch(scanDb ?? "", @"^[A-Za-z][A-Za-z0-9_]*$") ? scanDb : "app"));
                db = Sanitize(db); j.DbUsed = db; j.SqlUsed = sqlRel ?? j.SqlPath;
                if (txt == null && sql.Length > 0) j.Notes.Add("The SQL dump is not UTF-8; special characters may import wrong.");
                o.Payload["project.zip"] = ZipOf(files);
                o.Payload["database.sql"] = sql;
                string host = (cfg.Host ?? "localhost").Trim().ToLowerInvariant();
                bool tcp = host != "localhost" && host != "" && host != ":memory:";
                if (tcp && host != "127.0.0.1" && host != "::1") { tcp = false; j.Notes.Add("The project connects to the database host '" + host + "'. It was changed to the app's own local database."); }
                string pw = (cfg.Pass ?? "").Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "");
                o.Payload["app.properties"] = new UTF8Encoding(false).GetBytes("dbname=" + db + "\ndbuser=" + (cfg.User ?? "root") + "\ndbpass=" + pw + "\ntcp=" + (tcp ? "1" : "0") + "\ndbport=" + (string.IsNullOrEmpty(cfg.Port) ? "3306" : cfg.Port) + "\n");
                j.DbUser = cfg.User; j.DbHostCfg = host; j.DbTcp = tcp;
                o.RemovePrefixes.Add("project.zip"); o.RemovePrefixes.Add("database.sql"); o.RemovePrefixes.Add("app.properties");
                log("PHP project: " + files.Count + " files, database '" + db + "', user '" + cfg.User + "' (" + (cfg.Pass.Length > 0 ? "with password" : "no password") + "), host " + host + (tcp ? " (TCP mode)" : " (socket)") + ", dump " + sql.Length + " bytes");
            }
        }
        string kd = j.KeyDir ?? j.OutDir; Directory.CreateDirectory(kd);
        string kname = Regex.Replace(j.Package, @"[^A-Za-z0-9_.]", "") + "-key";
        j.KeyBase = Path.Combine(kd, kname);
        string central = KeysDir(); Directory.CreateDirectory(central);
        string[] kext = { ".key", ".cer", ".password.txt" };
        if (!File.Exists(j.KeyBase + ".key") && File.Exists(Path.Combine(central, kname + ".key")))
        {
            foreach (string e in kext) if (File.Exists(Path.Combine(central, kname + e))) File.Copy(Path.Combine(central, kname + e), j.KeyBase + e, true);
            log("Using the saved signing key for " + j.Package + " (so the app can update the one already installed).");
            j.KeyReused = true;
        }
        else if (File.Exists(j.KeyBase + ".key")) { log("Using the signing key in the output folder for " + j.Package + "."); j.KeyReused = true; }
        var key = AndroidPack.LoadOrCreateKey(j.KeyBase, j.Package);
        foreach (string e in kext) try { if (File.Exists(j.KeyBase + e) && !File.Exists(Path.Combine(central, kname + e))) File.Copy(j.KeyBase + e, Path.Combine(central, kname + e)); } catch { }
        if (!j.KeyReused) log("NEW signing key created for " + j.Package + ". An app already installed with this ID but another key will refuse the update (uninstall it first).");
        // the build number must only go up, per package
        int last = LastCode(j.Package);
        if (j.VersionCode <= last) { log("Build number " + j.VersionCode + " is not higher than the last build (" + last + "). Using " + (last + 1) + "."); j.VersionCode = last + 1; o.VersionCode = j.VersionCode; }
        string bn = j.BaseName ?? Slug(j.Package, j.VersionName);
        if (j.Apk) { j.ApkPath = Path.Combine(j.OutDir, bn + ".apk"); log("Building APK..."); AndroidPack.BuildApk(Tpl(j, k, ".apk", log), j.ApkPath, o, key); }
        if (j.Aab) { j.AabPath = Path.Combine(j.OutDir, bn + ".aab"); log("Building AAB..."); AndroidPack.BuildAab(Tpl(j, k, ".aab", log), j.AabPath, o, key); }
        SaveCode(j.Package, j.VersionCode);
        try
        {
            if (j.ApkPath != null) log("APK size: " + (new FileInfo(j.ApkPath).Length / 1048576) + " MB");
            if (j.AabPath != null) log("AAB size: " + (new FileInfo(j.AabPath).Length / 1048576) + " MB");
        }
        catch { }
    }
}
