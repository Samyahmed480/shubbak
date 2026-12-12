using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Looks at a site folder and works out, on its own, what kind of project it is,
// which config file holds the database settings, and whether there is an SQL
// dump to import. Everything is read-only: the folder is never modified.
internal sealed class SiteScan
{
    public bool IsPhp;
    public string Entry = "";          // index.php / public/index.php / index.html
    public string ConfigRel = "";      // includes/config.php
    public bool HasDb;
    public string DbHost = "127.0.0.1";
    public string DbName = "";
    public string DbUser = "";
    public string DbPass = "";
    public string SqlRel = "";
    public long SqlSize;
    public static string FmtSize(long b) { return b >= 1048576 ? (b / 1048576.0).ToString("0.0") + " MB" : b >= 1024 ? (b / 1024.0).ToString("0") + " KB" : b + " B"; }
    public string Framework = "";

    public bool FoundAnything
    {
        get { return IsPhp || HasDb || SqlRel.Length > 0; }
    }

    // One Arabic line for the UI.
    public string Summary()
    {
        List<string> parts = new List<string>();
        if (IsPhp) parts.Add(Framework.Length > 0 ? "موقع " + Framework : "موقع PHP");
        else parts.Add("ملفات ثابتة");
        if (HasDb)
        {
            string db = "قاعدة بيانات: " + (DbName.Length > 0 ? DbName : "(مش معروف اسمها)") +
                        (DbUser.Length > 0 ? " / " + DbUser : "");
            if (ConfigRel.Length > 0) db += " (من " + System.IO.Path.GetFileName(ConfigRel) + ")";
            parts.Add(db);
        }
        if (SqlRel.Length > 0) parts.Add("SQL: " + System.IO.Path.GetFileName(SqlRel) + (SqlSize > 0 ? " (" + FmtSize(SqlSize) + ")" : ""));
        else if (IsPhp && HasDb) parts.Add("مفيش ملف SQL في المجلد");
        return string.Join("  •  ", parts.ToArray());
    }
}

internal static class SiteScanner
{
    private const int MaxDepth = 3;
    private const int MaxFiles = 4000;

    private static readonly Dictionary<string, string> VarKinds = Build(
        "host:host,hostname,servername,server,db_host,dbhost,db_server,dbserver,mysql_host,database_host,db_hostname|" +
        "name:dbname,db_name,database,db,mysql_db,mysql_database,database_name,db_database|" +
        "user:user,username,dbuser,db_user,db_username,dbusername,uname,mysql_user,mysql_username,database_user,db_login,login|" +
        "pass:password,pass,dbpass,db_pass,db_password,dbpassword,pwd,passwd,mysql_pass,mysql_password,database_password,db_pwd");

    private static Dictionary<string, string> Build(string spec)
    {
        Dictionary<string, string> d = new Dictionary<string, string>();
        foreach (string part in spec.Split('|'))
        {
            string[] kv = part.Split(':');
            foreach (string n in kv[1].Split(',')) d[n] = kv[0];
        }
        return d;
    }

    private static readonly string[] SkipDirs = { "vendor", "node_modules", ".git", ".svn", "cache", "tmp", "temp", "logs", "storage", "uploads", "bower_components" };

    // Names that are very likely the DB config, best first.
    private static readonly string[] ConfigOrder =
    {
        "config.php", "wp-config.php", "configuration.php", "settings.php", "database.php", "db.php", "conn.php",
        "connection.php", "connect.php", "config.inc.php", "includes/config.php", "include/config.php",
        "config/config.php", "app/config/config.php", "application/config/database.php", "config/database.php",
        "inc/config.php", "core/config.php", "src/config.php", ".env"
    };

    public static SiteScan Scan(string folder)
    {
        SiteScan s = new SiteScan();
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return s;
            List<string> files = new List<string>();
            Walk(folder, "", 0, files);

            // --- what kind of project is it ---
            string[] entries = { "index.php", "public/index.php", "www/index.php", "app/index.php", "index.html", "index.htm", "public/index.html" };
            foreach (string e in entries)
            {
                if (File.Exists(Path.Combine(folder, e.Replace('/', Path.DirectorySeparatorChar)))) { s.Entry = e; break; }
            }
            foreach (string f in files)
            {
                if (f.EndsWith(".php", StringComparison.OrdinalIgnoreCase)) { s.IsPhp = true; break; }
            }
            if (!s.IsPhp && s.Entry.Length == 0)
            {
                foreach (string f in files)
                {
                    if (f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)) { s.Entry = f; break; }
                }
            }

            // --- framework ---
            if (File.Exists(Path.Combine(folder, "wp-config.php"))) s.Framework = "WordPress";
            else if (File.Exists(Path.Combine(folder, "artisan")) || File.Exists(Path.Combine(folder, "bootstrap", "app.php"))) s.Framework = "Laravel";
            else if (File.Exists(Path.Combine(folder, "application", "config", "database.php"))) s.Framework = "CodeIgniter";
            else if (File.Exists(Path.Combine(folder, "config", "config.php")) && File.Exists(Path.Combine(folder, "index.php"))) s.Framework = "";

            // --- database settings ---
            List<string> candidates = new List<string>();
            foreach (string name in ConfigOrder)
            {
                string norm = name.Replace('/', '/');
                foreach (string f in files)
                {
                    if (string.Equals(f.Replace('\\', '/'), norm, StringComparison.OrdinalIgnoreCase)) { if (!candidates.Contains(f)) candidates.Add(f); }
                }
            }
            // then anything whose name hints at config, shallow first
            foreach (string f in files)
            {
                if (candidates.Count >= 14) break;
                string n = Path.GetFileName(f).ToLowerInvariant();
                if (!(n.EndsWith(".php") || n.EndsWith(".inc") || n == ".env")) continue;
                if (n.Contains("config") || n.Contains("conn") || n.Contains("database") || n.Contains("db") || n.Contains("setting") || n == ".env")
                {
                    if (!candidates.Contains(f)) candidates.Add(f);
                }
            }

            foreach (string rel in candidates)
            {
                try
                {
                    string full = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(full)) continue;
                    FileInfo fi = new FileInfo(full);
                    if (fi.Length <= 0 || fi.Length > 512 * 1024) continue;
                    string text = File.ReadAllText(full, Encoding.UTF8);
                    SiteScan probe = new SiteScan();
                    if (rel.EndsWith(".env", StringComparison.OrdinalIgnoreCase)) ExtractEnv(text, probe);
                    else ExtractPhp(text, probe);
                    if (probe.DbName.Length > 0 || (probe.DbUser.Length > 0 && probe.DbPass.Length >= 0 && probe.HasDb))
                    {
                        s.ConfigRel = rel;
                        s.DbHost = probe.DbHost; s.DbName = probe.DbName; s.DbUser = probe.DbUser; s.DbPass = probe.DbPass;
                        s.HasDb = true;
                        break;
                    }
                }
                catch { }
            }
            if (!s.HasDb && s.IsPhp)
            {
                // A PHP app with no readable config still usually needs a database.
                bool anyConn = false;
                foreach (string rel in files)
                {
                    if (!rel.EndsWith(".php", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        string full = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
                        if (new FileInfo(full).Length > 512 * 1024) continue;
                        string t = File.ReadAllText(full, Encoding.UTF8);
                        if (Regex.IsMatch(t, @"mysqli_connect|new\s+mysqli|new\s+PDO|mysql_connect|PDO\s*\("))
                        {
                            anyConn = true;
                            SiteScan probe = new SiteScan();
                            ExtractPhp(t, probe);
                            if (probe.DbName.Length > 0 || probe.DbUser.Length > 0)
                            {
                                s.DbHost = probe.DbHost; s.DbName = probe.DbName; s.DbUser = probe.DbUser; s.DbPass = probe.DbPass;
                                s.HasDb = true;
                                s.ConfigRel = rel;
                                break;
                            }
                        }
                    }
                    catch { }
                }
                if (!s.HasDb && anyConn) s.HasDb = true;
            }

            // --- SQL dump ---
            s.SqlRel = FindSql(folder, files);
            if (s.SqlRel.Length > 0) { try { s.SqlSize = new System.IO.FileInfo(System.IO.Path.Combine(folder, s.SqlRel.Replace('/', System.IO.Path.DirectorySeparatorChar))).Length; } catch { } }
            if (!s.HasDb && s.SqlRel.Length > 0) s.HasDb = true;
            if (s.DbName.Length == 0 && (s.HasDb || s.IsPhp)) { try { s.DbName = Sanitize(new DirectoryInfo(folder).Name); } catch { } }
            if (s.DbUser.Length == 0 && s.HasDb) s.DbUser = "root";
        }
        catch { }
        return s;
    }

    private static string Sanitize(string name)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in (name ?? "")) if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
        string r = sb.ToString();
        if (r.Length > 0 && char.IsDigit(r[0])) r = "db" + r;
        return r.Length > 0 ? r.ToLowerInvariant() : "app";
    }

    private static void Walk(string root, string rel, int depth, List<string> files)
    {
        if (depth > MaxDepth || files.Count >= MaxFiles) return;
        string dir = rel.Length == 0 ? root : Path.Combine(root, rel);
        try
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                if (files.Count >= MaxFiles) return;
                files.Add(rel.Length == 0 ? Path.GetFileName(f) : rel.Replace('\\', '/') + "/" + Path.GetFileName(f));
            }
        }
        catch { }
        try
        {
            foreach (string d in Directory.GetDirectories(dir))
            {
                string name = Path.GetFileName(d).ToLowerInvariant();
                bool skip = false;
                foreach (string sk in SkipDirs) if (name == sk) { skip = true; break; }
                if (skip) continue;
                Walk(root, rel.Length == 0 ? name : rel + "/" + name, depth + 1, files);
            }
        }
        catch { }
    }

    private static string FindSql(string folder, List<string> files)
    {
        string best = null;
        int bestScore = -1;
        long bestSize = long.MaxValue;
        foreach (string rel in files)
        {
            if (!rel.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)) continue;
            if (rel.Split('/').Length > 3) continue;
            long size;
            try { size = new FileInfo(Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar))).Length; }
            catch { continue; }
            if (size <= 0 || size > 400L * 1024 * 1024) continue;
            string n = Path.GetFileName(rel).ToLowerInvariant();
            int score = 0;
            if (n.Contains("dump")) score = 5;
            else if (n.Contains("database")) score = 4;
            else if (n.Contains("backup")) score = 4;
            else if (n.Contains("schema")) score = 3;
            else if (n.Contains("install")) score = 2;
            else if (n.Contains("data")) score = 1;
            if (rel.Split('/').Length == 1) score += 1;
            if (score > bestScore || (score == bestScore && size < bestSize))
            {
                bestScore = score; bestSize = size; best = rel;
            }
        }
        return best ?? "";
    }

    private static void SetKind(SiteScan s, string kind, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        value = value.Trim();
        if (value.Length == 0 || value.Length > 128) return;
        if (value.IndexOf('$') >= 0 || value.IndexOf("<?", StringComparison.Ordinal) >= 0) return;
        if (kind == "host") { if (value == "localhost") value = "127.0.0.1"; s.DbHost = value; }
        else if (kind == "name") { if (s.DbName.Length == 0) s.DbName = value; }
        else if (kind == "user") { if (s.DbUser.Length == 0) s.DbUser = value; }
        else if (kind == "pass") { if (s.DbPass.Length == 0) s.DbPass = value; }
    }

    private static string KindOf(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (n.Length == 0) return null;
        string k;
        if (VarKinds.TryGetValue(n, out k)) return k;
        if (n.EndsWith("_host") || n.EndsWith("host")) return "host";
        if (n.EndsWith("_db") || n.EndsWith("_name") || n.EndsWith("dbname")) return "name";
        if (n.EndsWith("_user") || n.EndsWith("user")) return "user";
        if (n.EndsWith("_pass") || n.EndsWith("_password") || n.EndsWith("pwd")) return "pass";
        return null;
    }

    private static void ExtractEnv(string text, SiteScan s)
    {
        foreach (Match m in Regex.Matches(text, @"^[ \t]*(?:export[ \t]+)?([A-Za-z0-9_]+)[ \t]*=[ \t]*([^\r\n]*)", RegexOptions.Multiline))
        {
            string key = m.Groups[1].Value.ToUpperInvariant();
            string val = m.Groups[2].Value.Trim().Trim('"', '\'').Trim();
            if (val.Length == 0 || val.StartsWith("#")) continue;
            if (key.Contains("HOST")) SetKind(s, "host", val);
            else if (key.Contains("DATABASE") || key.Contains("DB_NAME") || key == "DB_DATABASE") SetKind(s, "name", val);
            else if (key.Contains("USER")) SetKind(s, "user", val);
            else if (key.Contains("PASS")) SetKind(s, "pass", val);
        }
        if (s.DbName.Length > 0 || s.DbUser.Length > 0) s.HasDb = true;
    }

    private static void ExtractPhp(string text, SiteScan s)
    {
        // new PDO('mysql:host=h;dbname=n', 'user', 'pass')
        foreach (Match m in Regex.Matches(text, @"mysql\s*:\s*host=([^;'""]*)\s*;\s*(?:[^'"";]*;)*\s*dbname=([^;'""]*)", RegexOptions.IgnoreCase))
        {
            SetKind(s, "host", m.Groups[1].Value);
            SetKind(s, "name", m.Groups[2].Value);
        }
        foreach (Match m in Regex.Matches(text, @"new\s+PDO\s*\(\s*['""][^'""]*['""]\s*,\s*['""]([^'""]*)['""]\s*,\s*['""]([^'""]*)['""]"))
        {
            SetKind(s, "user", m.Groups[1].Value);
            SetKind(s, "pass", m.Groups[2].Value);
        }
        // mysqli_connect('h','u','p','n')
        foreach (Match m in Regex.Matches(text, @"(?:mysqli_connect|mysql_connect|new\s+mysqli)\s*\(\s*['""]([^'""]*)['""]\s*,\s*['""]([^'""]*)['""]\s*,\s*['""]([^'""]*)['""]\s*(?:,\s*['""]([^'""]*)['""])?"))
        {
            SetKind(s, "host", m.Groups[1].Value);
            SetKind(s, "user", m.Groups[2].Value);
            SetKind(s, "pass", m.Groups[3].Value);
            if (m.Groups[4].Success) SetKind(s, "name", m.Groups[4].Value);
        }
        // define('DB_NAME', 'x')
        foreach (Match m in Regex.Matches(text, @"define\s*\(\s*['""]([A-Za-z0-9_]+)['""]\s*,\s*['""]([^'""]*)['""]"))
        {
            string kind = KindOf(m.Groups[1].Value);
            if (kind != null) SetKind(s, kind, m.Groups[2].Value);
        }
        // $dbname = 'x';   $host = 'x';
        foreach (Match m in Regex.Matches(text, @"\$([A-Za-z_][A-Za-z0-9_]*)\s*=\s*['""]([^'""]*)['""]"))
        {
            string kind = KindOf(m.Groups[1].Value);
            if (kind != null) SetKind(s, kind, m.Groups[2].Value);
        }
        // 'database' => 'x'
        foreach (Match m in Regex.Matches(text, @"['""]([A-Za-z_]+)['""]\s*=>\s*['""]([^'""]*)['""]"))
        {
            string kind = KindOf(m.Groups[1].Value);
            if (kind != null) SetKind(s, kind, m.Groups[2].Value);
        }
        if (s.DbName.Length > 0 || s.DbUser.Length > 0) s.HasDb = true;
    }
}

