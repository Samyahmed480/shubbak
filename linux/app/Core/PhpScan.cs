using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Looks for PHP 8-only syntax/functions in a project folder, so the builder can warn
// before packing it with PHP 7.4 (Windows 7 tier), where such code gives a parse error / HTTP 500.
internal static class PhpScan
{
    private static readonly KeyValuePair<string, Regex>[] Rules = new[]
    {
        new KeyValuePair<string, Regex>("match (...) { ... }", new Regex(@"(?<![\w>:$])match\s*\([^;{}]*\)\s*\{", RegexOptions.Compiled)),
        new KeyValuePair<string, Regex>("?-> (nullsafe)", new Regex(@"\?->", RegexOptions.Compiled)),
        new KeyValuePair<string, Regex>("enum", new Regex(@"^\s*(?:final\s+)?enum\s+[A-Za-z_]\w*\s*(?::\s*\w+\s*)?(?:implements[^{]*)?\{", RegexOptions.Compiled | RegexOptions.Multiline)),
        new KeyValuePair<string, Regex>("#[Attribute]", new Regex(@"^\s*#\[[A-Za-z\\]", RegexOptions.Compiled | RegexOptions.Multiline)),
        new KeyValuePair<string, Regex>("str_contains/str_starts_with/str_ends_with", new Regex(@"(?<![\w>:$])str_(?:contains|starts_with|ends_with)\s*\(", RegexOptions.Compiled)),
        new KeyValuePair<string, Regex>("constructor property promotion", new Regex(@"__construct\s*\([^)]*\b(?:public|private|protected)\s+(?:readonly\s+)?(?:\??[\w\\|]+\s+)?\$", RegexOptions.Compiled)),
        new KeyValuePair<string, Regex>("union types / mixed / static return", new Regex(@"(?:function\s+\w+\s*\([^)]*\)\s*:\s*(?:[\w\\]+\|[\w\\|]+|mixed|static)\s*[{;])|(?:\(\s*(?:[\w\\]+\|[\w\\|]+|mixed)\s+\$)", RegexOptions.Compiled)),
        new KeyValuePair<string, Regex>("named arguments", new Regex(@"\b(?:htmlspecialchars|json_encode|array_slice|number_format|in_array|str_pad|explode|implode)\s*\([^;)]*\b[a-z_]{3,}:\s*[\$'""\d\w]", RegexOptions.Compiled)),
    };

    // Returns a short Arabic description of the first PHP 8-only finding, or null.
    public static string FindPhp8Only(string folder)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
            int files = 0;
            foreach (string f in Directory.EnumerateFiles(folder, "*.php", SearchOption.AllDirectories))
            {
                string low = f.ToLowerInvariant();
                if (low.Contains("\\vendor\\") || low.Contains("/vendor/") || low.Contains("\\node_modules\\")) continue;
                if (++files > 1500) break;
                FileInfo fi = new FileInfo(f);
                if (fi.Length > 3 * 1024 * 1024) continue;
                string text = File.ReadAllText(f, Encoding.UTF8);
                foreach (KeyValuePair<string, Regex> r in Rules)
                {
                    Match m = r.Value.Match(text);
                    if (!m.Success) continue;
                    int line = 1;
                    for (int i = 0; i < m.Index; i++) if (text[i] == '\n') line++;
                    string rel = f.Length > folder.Length ? f.Substring(folder.Length).TrimStart('\\', '/') : f;
                    return r.Key + "  (" + rel + " سطر " + line + ")";
                }
            }
        }
        catch { }
        return null;
    }
}

