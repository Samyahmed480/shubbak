using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Build-time: finds CSS/JS/font/image files the site loads from the internet (CDNs, Google Fonts), downloads them,
// and rewrites the references in the bundled COPY so the app works with no internet. The user's folder is never touched.
internal sealed class AssetBundler
{
    public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();   // local name -> bytes
    public readonly List<string> Notes = new List<string>();
    public int Rewritten, Failed, FilesChanged;
    private readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // url -> local name ("" = failed)
    private long total;
    private const long MaxTotal = 80L * 1024 * 1024, MaxOne = 20L * 1024 * 1024;
    private const string Dir = "_shubbak_assets";
    public const string UA = "Mozilla/5.0 (Windows NT 6.1; WOW64; Trident/7.0; rv:11.0) like Gecko";

    private static readonly Regex Tag = new Regex(@"<(link|script|img|source)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex Attr = new Regex(@"\b(href|src)\s*=\s*([""'])((?:https?:)?//[^""'\s<>?]*?(?:\?[^""'\s<>]*)?)\2", RegexOptions.IgnoreCase);
    private static readonly Regex CssUrl = new Regex(@"url\(\s*([""']?)((?:https?:)?//[^)""'\s]+)\1\s*\)", RegexOptions.IgnoreCase);
    private static readonly Regex CssImp = new Regex(@"@import\s+([""'])((?:https?:)?//[^""']+)\1", RegexOptions.IgnoreCase);

    private static bool Skippable(string rel)
    {
        string r = rel.Replace('\\', '/').ToLowerInvariant();
        return r.StartsWith("vendor/") || r.StartsWith("node_modules/") || r.StartsWith(Dir + "/") || r.Contains("/node_modules/");
    }

    // Returns the new bytes, or null when nothing changed.
    public byte[] Process(string rel, byte[] raw)
    {
        string ext = Path.GetExtension(rel).ToLowerInvariant();
        if (ext != ".php" && ext != ".html" && ext != ".htm" && ext != ".css" && ext != ".phtml" && ext != ".tpl") return null;
        if (raw.Length > 3000000 || Skippable(rel)) return null;
        string txt;
        try { txt = new UTF8Encoding(false, true).GetString(raw); } catch { return null; }   // legacy encodings: leave the file alone
        bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
        if (bom) txt = txt.TrimStart('\uFEFF');
        string orig = txt;
        bool css = ext == ".css";
        if (!css)
        {
            txt = Tag.Replace(txt, delegate (Match tm)
            {
                string tag = tm.Value;
                string kind = tm.Groups[1].Value.ToLowerInvariant();
                if (kind == "link" && Regex.IsMatch(tag, @"rel\s*=\s*[""']?(preconnect|dns-prefetch)", RegexOptions.IgnoreCase)) return tag;
                return Attr.Replace(tag, delegate (Match am)
                {
                    string loc = Fetch(am.Groups[3].Value, 0);
                    if (loc == null) return am.Value;
                    return am.Groups[1].Value + "=" + am.Groups[2].Value + "/" + Dir + "/" + loc + am.Groups[2].Value;
                });
            });
        }
        txt = CssImp.Replace(txt, delegate (Match m)
        {
            string loc = Fetch(m.Groups[2].Value, 0);
            return loc == null ? m.Value : "@import " + m.Groups[1].Value + "/" + Dir + "/" + loc + m.Groups[1].Value;
        });
        txt = CssUrl.Replace(txt, delegate (Match m)
        {
            string loc = Fetch(m.Groups[2].Value, 0);
            return loc == null ? m.Value : "url(" + m.Groups[1].Value + "/" + Dir + "/" + loc + m.Groups[1].Value + ")";
        });
        if (txt == orig) return null;
        FilesChanged++;
        return new UTF8Encoding(bom).GetBytes(txt);
    }

    private static string Norm(string u)
    {
        if (u.StartsWith("//")) u = "https:" + u;
        return u;
    }

    private static bool Bad(string u)
    {
        if (u.IndexOf('$') >= 0 || u.IndexOf('{') >= 0 || u.IndexOf("<?") >= 0 || u.IndexOf("%7B") >= 0) return true;
        Uri uri;
        if (!Uri.TryCreate(u, UriKind.Absolute, out uri)) return true;
        string h = uri.Host.ToLowerInvariant();
        if (h == "localhost" || h == "127.0.0.1" || h.IndexOf('.') < 0 || h == "www.w3.org" || h == "schemas.microsoft.com") return true;
        return false;
    }

    // Downloads one URL (and, for CSS, everything it pulls in). Returns the local file name or null on failure.
    private string Fetch(string url, int depth)
    {
        url = Norm(url.Replace("&amp;", "&"));
        if (Bad(url)) return null;
        string have;
        if (map.TryGetValue(url, out have)) return have.Length == 0 ? null : have;
        map[url] = "";
        if (depth > 3 || total > MaxTotal) { Failed++; Notes.Add("تخطيت (حدّ الحجم/العمق): " + url); return null; }
        byte[] data; string ctype;
        if (!Download(url, out data, out ctype)) { Failed++; return null; }
        total += data.Length;
        Uri uri = new Uri(url);
        string e = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        bool isCss = e == ".css" || (ctype != null && ctype.ToLowerInvariant().Contains("text/css"));
        if (e.Length == 0 || e.Length > 6)
        {
            if (isCss) e = ".css";
            else if (ctype != null && ctype.Contains("javascript")) e = ".js";
            else e = ".bin";
        }
        if (isCss) e = ".css";
        string name;
        using (SHA1 sh = SHA1.Create())
        {
            byte[] h = sh.ComputeHash(Encoding.UTF8.GetBytes(url));
            StringBuilder sb = new StringBuilder(); for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2"));
            string stem = Regex.Replace(Path.GetFileNameWithoutExtension(uri.AbsolutePath), "[^A-Za-z0-9_.-]", "");
            if (stem.Length > 30) stem = stem.Substring(0, 30);
            name = (stem.Length > 0 ? stem + "-" : "") + sb + e;
        }
        map[url] = name;
        if (isCss)
        {
            string css;
            try { css = new UTF8Encoding(false, true).GetString(data).TrimStart('\uFEFF'); }
            catch { css = null; }
            if (css != null)
            {
                Uri baseUri = uri;
                css = CssImp.Replace(css, delegate (Match m) { string l = Fetch(Resolve(baseUri, m.Groups[2].Value), depth + 1); return l == null ? m.Value : "@import " + m.Groups[1].Value + l + m.Groups[1].Value; });
                css = Regex.Replace(css, @"@import\s+url\(\s*([""']?)([^)""'\s]+)\1\s*\)", delegate (Match m)
                {
                    string r = Resolve(baseUri, m.Groups[2].Value); if (r == null) return m.Value;
                    string l = Fetch(r, depth + 1); return l == null ? m.Value : "@import url(" + l + ")";
                }, RegexOptions.IgnoreCase);
                css = Regex.Replace(css, @"url\(\s*([""']?)([^)""'\s]+)\1\s*\)", delegate (Match m)
                {
                    string v = m.Groups[2].Value;
                    if (v.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || v.StartsWith("#")) return m.Value;
                    string r = Resolve(baseUri, v); if (r == null) return m.Value;
                    string l = Fetch(r, depth + 1);
                    if (l == null) return m.Value;
                    int q = v.IndexOf('#'); string frag = q >= 0 && v.IndexOf('?') < 0 ? v.Substring(q) : "";
                    return "url(" + m.Groups[1].Value + l + frag + m.Groups[1].Value + ")";
                }, RegexOptions.IgnoreCase);
                data = new UTF8Encoding(false).GetBytes(css);
            }
        }
        Files[name] = data;
        Rewritten++;
        return name;
    }

    private static string Resolve(Uri baseUri, string v)
    {
        try
        {
            if (v.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return null;
            Uri r = new Uri(baseUri, v.Replace("&amp;", "&"));
            if (r.Scheme != "http" && r.Scheme != "https") return null;
            return r.GetLeftPart(UriPartial.Query);
        }
        catch { return null; }
    }

    private bool Download(string url, out byte[] data, out string ctype)
    {
        data = null; ctype = null;
        string err = "";
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(192 | 768 | 3072);
                HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url);
                rq.UserAgent = UA; rq.Timeout = 25000; rq.ReadWriteTimeout = 25000; rq.AllowAutoRedirect = true;
                rq.Accept = "*/*";
                using (HttpWebResponse rs = (HttpWebResponse)rq.GetResponse())
                {
                    ctype = rs.ContentType;
                    if (rs.ContentLength > MaxOne) { Notes.Add("كبير أوي، اتخطى: " + url); return false; }
                    using (Stream s = rs.GetResponseStream())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[65536]; int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0) { ms.Write(buf, 0, n); if (ms.Length > MaxOne) { Notes.Add("كبير أوي، اتخطى: " + url); return false; } }
                        data = ms.ToArray();
                    }
                }
                return true;
            }
            catch (WebException wex)
            {
                err = wex.Message;
                HttpWebResponse r = wex.Response as HttpWebResponse;
                if (r != null && (int)r.StatusCode >= 400 && (int)r.StatusCode < 500) break;
            }
            catch (Exception ex) { err = ex.Message; }
            System.Threading.Thread.Sleep(700 * (attempt + 1));
        }
        Notes.Add("ما قدرتش أنزّل: " + url + " (" + err + ")");
        return false;
    }

    // Checks the site files for things the old IE engine cannot draw (Windows 7 with no Edge/Chrome/Firefox).
    public static List<string> CompatNotes(string www)
    {
        List<string> o = new List<string>();
        bool grid = false, vars = false, clamp = false, tw = false, flexgap = false, inset = false, aspect = false;
        int files = 0;
        try
        {
            foreach (string f in Directory.GetFiles(www, "*.*", SearchOption.AllDirectories))
            {
                string e = Path.GetExtension(f).ToLowerInvariant();
                if (e != ".css" && e != ".php" && e != ".html" && e != ".htm") continue;
                string rel = f.Substring(www.Length).TrimStart('\\', '/');
                if (Skippable(rel) || files++ > 300) continue;
                if (new FileInfo(f).Length > 2000000) continue;
                string t = File.ReadAllText(f);
                if (!grid && Regex.IsMatch(t, @"display\s*:\s*grid|grid-template")) grid = true;
                if (!vars && Regex.IsMatch(t, @"var\(\s*--")) vars = true;
                if (!clamp && Regex.IsMatch(t, @"\b(clamp|min|max)\(\s*[0-9.]+(px|rem|vw|%)")) clamp = true;
                if (!tw && Regex.IsMatch(t, @"cdn\.tailwindcss\.com|tailwindcss")) tw = true;
                if (!flexgap && Regex.IsMatch(t, @"(?<![a-z-])gap\s*:")) flexgap = true;
                if (!inset && Regex.IsMatch(t, @"(?<![a-z-])inset\s*:")) inset = true;
                if (!aspect && Regex.IsMatch(t, @"aspect-ratio\s*:")) aspect = true;
            }
        }
        catch { }
        if (tw) o.Add("الموقع بيستخدم Tailwind. وده بيشتغل بالجافاسكربت الحديث وبيتشوه أو مش بيظهر خالص في IE (اللي في ويندوز 7 من غير Edge/Chrome/Firefox).");
        if (vars) o.Add("فيه متغيّرات CSS (var(--...)). IE مابيفهمهاش، فالألوان والتنسيق بيضيعوا.");
        if (grid) o.Add("فيه CSS Grid. IE11 بيدعمه بشكل قديم ومختلف، فالتخطيط بيبوظ.");
        if (clamp) o.Add("فيه clamp()/min()/max() في CSS. IE مابيفهمهاش.");
        if (flexgap || inset || aspect) o.Add("فيه gap/inset/aspect-ratio. IE مابيدعمهاش فالمسافات والتخطيط بيتغيّر.");
        if (o.Count > 0) o.Add("الحل على ويندوز 7: فعّل خيار تضمين المتصفح في خطوة الإنشاء (Firefox ESR 115 جوه البرنامج)، أو ثبّت Chrome 109 / Firefox ESR 115 على الجهاز.");
        return o;
    }
}

