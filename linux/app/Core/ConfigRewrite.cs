using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Best-effort rewrite of the site's DB settings on a COPY of each file (the original folder is never touched).
// Covered: define('DB_*',..), $var = '..', 'key' => '..', mysqli_connect / new mysqli / mysql_connect literal args,
// new PDO('mysql:host=..;dbname=..','user','pass') literal args, DSN strings, and .env files (DB_HOST, DB_DATABASE...).
internal sealed class ConfigRewriter
{
    private readonly string host, dbName, dbUser, dbPass;
    public readonly List<string> Changes = new List<string>();
    public bool ChangedName;
    // True when the project's own config carries a DB name, even when that value already equals ours.
    // BundleBuilder gates its abort on this: the GUI fills its boxes from the project's config file,
    // so a normal project produces zero changes and must still build.
    public bool SawDbName;
    public int FilesChanged;
    private string curFile;

    public ConfigRewriter(string dbName, string dbUser, string dbPass)
    {
        host = "127.0.0.1"; this.dbName = dbName; this.dbUser = dbUser; this.dbPass = dbPass;
    }

    private static readonly Dictionary<string, string> VarKinds = Build(
        "host:host,hostname,servername,server,db_host,dbhost,db_server,dbserver,mysql_host,database_host,db_hostname|" +
        "name:dbname,db_name,database,db,dbn,mysql_db,mysql_database,database_name,db_database|" +
        "user:user,username,dbuser,db_user,db_username,dbusername,uname,mysql_user,mysql_username,database_user,db_login,login|" +
        "pass:password,pass,dbpass,db_pass,db_password,dbpassword,pwd,passwd,mysql_pass,mysql_password,database_password,db_pwd");
    private static readonly Dictionary<string, string> KeyKinds = Build(
        "host:host,hostname,servername,server,db_host,dbhost|" +
        "name:dbname,database,db_name,db,dbdatabase,database_name|" +
        "user:username,user,dbuser,db_user,db_username|" +
        "pass:password,pass,dbpass,db_pass,db_password,pwd");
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

    private static bool IsConfigName(string rel)
    {
        string n = Path.GetFileName(rel).ToLowerInvariant();
        string[] hints = { "config", "conn", "db", "database", "settings", "setup", "init", "constants", "env", "credential" };
        foreach (string h in hints) if (n.Contains(h)) return true;
        return false;
    }

    private string ValueFor(string kind)
    {
        return kind == "host" ? host : kind == "name" ? dbName : kind == "user" ? dbUser : dbPass;
    }

    private static string Label(string kind) { return kind == "host" ? "host" : kind == "name" ? "اسم القاعدة" : kind == "user" ? "المستخدم" : "الباسورد"; }

    private void Note(string kind, string old, string neu, string what)
    {
        if (kind == "name") ChangedName = true;
        string o = kind == "pass" ? "***" : old, n = kind == "pass" ? "***" : neu;
        Changes.Add(curFile + ": " + what + " " + Label(kind) + "  " + o + " ← " + n);
    }

    // Records that a DB-name setting was seen, whether or not it needed rewriting.
    private void MarkName(string kind) { if (kind == "name") SawDbName = true; }

    // Returns new bytes, or null if the file needs no change / is not a candidate.
    public byte[] Process(string rel, byte[] data)
    {
        string lower = rel.Replace('\\', '/').ToLowerInvariant();
        if (lower.Contains("/vendor/") || lower.StartsWith("vendor/") || lower.Contains("node_modules/")) return null;
        string fn = Path.GetFileName(lower);
        bool isEnv = fn == ".env" || fn.StartsWith(".env.") || fn.EndsWith(".env");
        bool isPhp = fn.EndsWith(".php") || fn.EndsWith(".inc");
        if (!isEnv && !isPhp) return null;
        if (data.Length > 1048576 || data.Length == 0) return null;
        if (fn.EndsWith(".env.example") || fn.EndsWith(".env.sample")) return null;
        bool bom = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF;
        string text;
        try { text = new UTF8Encoding(false, true).GetString(data, bom ? 3 : 0, data.Length - (bom ? 3 : 0)); }
        catch { return null; }
        curFile = rel.Replace('\\', '/');
        int before = Changes.Count;
        string res = isEnv ? RewriteEnv(text) : RewritePhp(text, IsConfigName(rel));
        if (Changes.Count == before || res == text) return null;
        FilesChanged++;
        byte[] body = new UTF8Encoding(false).GetBytes(res);
        if (!bom) return body;
        byte[] withBom = new byte[body.Length + 3];
        withBom[0] = 0xEF; withBom[1] = 0xBB; withBom[2] = 0xBF;
        Buffer.BlockCopy(body, 0, withBom, 3, body.Length);
        return withBom;
    }

    private string RewriteEnv(string t)
    {
        Regex r = new Regex(@"^([ \t]*(?:export[ \t]+)?)(DB_HOST|DB_HOSTNAME|DB_DATABASE|DB_NAME|DB_USERNAME|DB_USER|DB_PASSWORD|DB_PASS|MYSQL_HOST|MYSQL_DATABASE|MYSQL_USER|MYSQL_PASSWORD)([ \t]*=[ \t]*)([^\r\n]*)", RegexOptions.Multiline);
        return r.Replace(t, delegate (Match m)
        {
            string key = m.Groups[2].Value.ToUpperInvariant();
            string kind = key.Contains("HOST") ? "host" : (key.Contains("PASS") ? "pass" : (key.Contains("USER") ? "user" : "name"));
            MarkName(kind);
            string old = m.Groups[4].Value.Trim().Trim('"', '\'');
            string nv = ValueFor(kind);
            if (old == nv) return m.Value;
            Note(kind, old, nv, key);
            return m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + nv;
        });
    }

    private static bool Plain(string v) { return v.IndexOf('$') < 0 && v.IndexOf('{') < 0; }

    private string RewritePhp(string t, bool configName)
    {
        bool hasConn = Regex.IsMatch(t, @"mysqli_connect|new\s+mysqli|mysql_connect|new\s+PDO|mysqli_init|DB_HOST|DB_NAME", RegexOptions.IgnoreCase);

        // 1) define('DB_NAME', 'x');
        t = Regex.Replace(t, @"(define\s*\(\s*)(['""])([A-Za-z0-9_]+)\2(\s*,\s*)(['""])((?:(?!\5).)*)\5(\s*\))", delegate (Match m)
        {
            string c = m.Groups[3].Value.ToUpperInvariant();
            if (!(c.Contains("DB") || c.Contains("DATABASE") || c.Contains("MYSQL"))) return m.Value;
            if (c.Contains("PORT") || c.Contains("CHARSET") || c.Contains("COLLATE") || c.Contains("TYPE") || c.Contains("PREFIX") || c.Contains("DRIVER")) return m.Value;
            string kind = (c.Contains("PASS") || c.Contains("PWD")) ? "pass" : c.Contains("USER") ? "user" : (c.Contains("HOST") || c.Contains("SERVER")) ? "host" : (c.Contains("NAME") || c.Contains("DATABASE")) ? "name" : null;
            if (kind == null) return m.Value;
            MarkName(kind);
            string nv = ValueFor(kind);
            if (m.Groups[6].Value == nv) return m.Value;
            Note(kind, m.Groups[6].Value, nv, "define(" + m.Groups[3].Value + ")");
            return m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + m.Groups[2].Value + m.Groups[4].Value + "'" + nv + "'" + m.Groups[7].Value;
        });

        // 2) $var = 'x';   (only in config-like files or files that connect to a DB)
        if (configName || hasConn)
        {
            // Matches an assignment at the start of a statement, not only at the start of a line:
            // several settings often sit on one line ("$host=..; $dbname=..;").
            t = Regex.Replace(t, @"(?<=[;{}\r\n]|^)([ \t]*\$)([A-Za-z_][A-Za-z0-9_]*)([ \t]*=[ \t]*)(['""])((?:(?!\4).)*)\4([ \t]*;)", delegate (Match m)
            {
                string name = m.Groups[2].Value.ToLowerInvariant();
                string kind;
                if (!VarKinds.TryGetValue(name, out kind)) return m.Value;
                bool generic = name == "user" || name == "username" || name == "password" || name == "pass" || name == "login" || name == "pwd" || name == "passwd" || name == "server" || name == "host" || name == "hostname" || name == "database" || name == "db" || name == "uname";
                // In a file that looks like configuration, plain names like $user are trusted even
                // without a connection call in the same file.
                if (generic && !hasConn && !configName) return m.Value;
                MarkName(kind);
                string old = m.Groups[5].Value;
                if (!Plain(old)) return m.Value;
                string nv = ValueFor(kind);
                if (old == nv) return m.Value;
                Note(kind, old, nv, "$" + m.Groups[2].Value);
                return m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + "'" + nv + "'" + m.Groups[6].Value;
            }, RegexOptions.Multiline);

            // 3) 'host' => 'x'
            t = Regex.Replace(t, @"(['""])([A-Za-z_]+)\1(\s*=>\s*)(['""])((?:(?!\4).)*)\4", delegate (Match m)
            {
                string key = m.Groups[2].Value.ToLowerInvariant();
                string kind;
                if (!KeyKinds.TryGetValue(key, out kind)) return m.Value;
                string old = m.Groups[5].Value;
                if (!Plain(old)) return m.Value;
                if ((key == "name" || key == "db") && !configName) return m.Value;
                MarkName(kind);
                string nv = ValueFor(kind);
                if (old == nv) return m.Value;
                Note(kind, old, nv, "'" + m.Groups[2].Value + "' =>");
                return m.Groups[1].Value + m.Groups[2].Value + m.Groups[1].Value + m.Groups[3].Value + "'" + nv + "'";
            });
        }

        // 4) DSN strings: 'mysql:host=...;dbname=...'
        t = Regex.Replace(t, @"(['""])(mysql:[^'""\r\n]*)\1", delegate (Match m)
        {
            string dsn = m.Groups[2].Value;
            string nd = Regex.Replace(dsn, @"(host=)([^;]*)", delegate (Match h)
            {
                if (!Plain(h.Groups[2].Value) || h.Groups[2].Value == host) return h.Value;
                Note("host", h.Groups[2].Value, host, "DSN"); return h.Groups[1].Value + host;
            });
            nd = Regex.Replace(nd, @"(dbname=)([^;]*)", delegate (Match h)
            {
                SawDbName = true;
                if (!Plain(h.Groups[2].Value) || h.Groups[2].Value == dbName) return h.Value;
                Note("name", h.Groups[2].Value, dbName, "DSN"); return h.Groups[1].Value + dbName;
            });
            return nd == dsn ? m.Value : m.Groups[1].Value + nd + m.Groups[1].Value;
        });

        // 5) connection calls with literal arguments
        t = RewriteCalls(t, @"mysqli_connect\s*\(", new[] { "host", "user", "pass", "name" }, "mysqli_connect");
        t = RewriteCalls(t, @"new\s+mysqli\s*\(", new[] { "host", "user", "pass", "name" }, "new mysqli");
        t = RewriteCalls(t, @"mysql_connect\s*\(", new[] { "host", "user", "pass" }, "mysql_connect");
        t = RewriteCalls(t, @"new\s+PDO\s*\(", new[] { null, "user", "pass" }, "new PDO");
        return t;
    }

    private string RewriteCalls(string t, string openPattern, string[] kinds, string what)
    {
        StringBuilder sb = new StringBuilder();
        int pos = 0;
        Regex open = new Regex(openPattern);
        while (true)
        {
            Match m = open.Match(t, pos);
            if (!m.Success) break;
            int start = m.Index + m.Length;
            List<int[]> args = new List<int[]>();
            int depth = 1, i = start, argStart = start;
            char q = '\0';
            for (; i < t.Length && depth > 0; i++)
            {
                char c = t[i];
                if (q != '\0') { if (c == '\\') i++; else if (c == q) q = '\0'; continue; }
                if (c == '\'' || c == '"') q = c;
                else if (c == '(' || c == '[') depth++;
                else if (c == ')' || c == ']') { depth--; if (depth == 0) { args.Add(new[] { argStart, i }); } }
                else if (c == ',' && depth == 1) { args.Add(new[] { argStart, i }); argStart = i + 1; }
            }
            if (depth != 0) { sb.Append(t, pos, m.Index + m.Length - pos); pos = m.Index + m.Length; continue; }
            sb.Append(t, pos, start - pos);
            int cursor = start;
            for (int a = 0; a < args.Count; a++)
            {
                int s = args[a][0], e = args[a][1];
                sb.Append(t, cursor, s - cursor);
                string raw = t.Substring(s, e - s);
                string kind = a < kinds.Length ? kinds[a] : null;
                Match lit = Regex.Match(raw, @"^(\s*)(['""])((?:(?!\2).)*)\2(\s*)$", RegexOptions.Singleline);
                if (kind == "name" && lit.Success) SawDbName = true;
                if (kind != null && lit.Success && Plain(lit.Groups[3].Value))
                {
                    string nv = ValueFor(kind);
                    if (lit.Groups[3].Value != nv)
                    {
                        Note(kind, lit.Groups[3].Value, nv, what + "()");
                        raw = lit.Groups[1].Value + "'" + nv + "'" + lit.Groups[4].Value;
                    }
                }
                sb.Append(raw);
                cursor = e;
            }
            sb.Append(t, cursor, i - cursor);
            pos = i;
        }
        sb.Append(t, pos, t.Length - pos);
        return sb.ToString();
    }
}
