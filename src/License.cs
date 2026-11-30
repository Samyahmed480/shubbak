using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

// Subscription / license gate for bundle apps. Config keys in shubbak.cfg:
// lic=1 licexp=days|date|none licdays=30 licdate=yyyy-MM-dd licdev=1 licmode=offline|server licurl=... licgrace=3
// afterkind=url|html|msg afterurl=... aftermsg=... afterhtml64=<base64>
internal static partial class BundleProgram
{
    private static string MachineId()
    {
        string g = "";
        try { g = (string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", ""); } catch { }
        string raw = g + "|" + Environment.MachineName;
        using (SHA256 sha = SHA256.Create())
        {
            byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            StringBuilder b = new StringBuilder(); for (int i = 0; i < 8; i++) b.Append(h[i].ToString("x2")); return b.ToString();
        }
    }

    private static Dictionary<string, string> LoadState(string path)
    {
        Dictionary<string, string> d = new Dictionary<string, string>();
        try { foreach (string l in File.ReadAllLines(path)) { int e = l.IndexOf('='); if (e > 0) d[l.Substring(0, e)] = l.Substring(e + 1); } } catch { }
        return d;
    }

    private static void SaveState(string path, Dictionary<string, string> d)
    {
        try { StringBuilder b = new StringBuilder(); foreach (KeyValuePair<string, string> kv in d) b.AppendLine(kv.Key + "=" + kv.Value); File.WriteAllText(path, b.ToString()); } catch { }
    }

    private static long Tk(Dictionary<string, string> d, string k) { string v; long r; return d.TryGetValue(k, out v) && long.TryParse(v, out r) ? r : 0; }

    // null = allowed, otherwise a short reason: expired | clock | device | offline
    internal static string LicenseCheck(DateTime nowUtc)
    {
        string sp = Path.Combine(root, "lic.dat");
        Dictionary<string, string> st = LoadState(sp);
        long now = nowUtc.Ticks;
        string dev = MachineId();
        string mode = Cfg("licmode", "offline");
        if (mode == "server")
        {
            string url = Cfg("licurl", "");
            string q = (url.Contains("?") ? "&" : "?") + "lic=" + Uri.EscapeDataString(Cfg("id", "app")) + "&dev=" + dev + "&max=" + Cfg("licdev", "1");
            try
            {
                using (WebClient w = new WebClient())
                {
                    w.Encoding = Encoding.UTF8;
                    string body = w.DownloadString(url + q);
                    Dictionary<string, string> r = new Dictionary<string, string>();
                    foreach (string l in body.Replace("\r", "").Split('\n')) { int e = l.IndexOf('='); if (e > 0) r[l.Substring(0, e).Trim()] = l.Substring(e + 1).Trim(); }
                    if (r.ContainsKey("ok") && r["ok"] == "1") { st["lastok"] = now.ToString(); SaveState(sp, st); return null; }
                    string why = r.ContainsKey("reason") ? r["reason"] : "expired";
                    return why == "device" ? "device" : "expired";
                }
            }
            catch (Exception ex)
            {
                Log("license server unreachable: " + ex.Message);
                int grace = 3; int.TryParse(Cfg("licgrace", "3"), out grace);
                long lastok = Tk(st, "lastok");
                if (lastok > 0 && now - lastok <= TimeSpan.FromDays(grace).Ticks && now >= lastok) return null;
                return "offline";
            }
        }
        // offline
        if (st.ContainsKey("dev") && st["dev"] != dev) return "device";
        long first = Tk(st, "first"), last = Tk(st, "last");
        if (first == 0) { first = now; st["first"] = first.ToString(); }
        st["dev"] = dev;
        if (last > 0 && now < last - TimeSpan.FromMinutes(10).Ticks) { SaveState(sp, st); return "clock"; }
        if (now > last) st["last"] = now.ToString();
        SaveState(sp, st);
        string kind = Cfg("licexp", "none");
        if (kind == "days")
        {
            int days = 30; int.TryParse(Cfg("licdays", "30"), out days);
            if (now > first + TimeSpan.FromDays(days).Ticks) return "expired";
        }
        else if (kind == "date")
        {
            DateTime d;
            if (DateTime.TryParseExact(Cfg("licdate", ""), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d))
                if (nowUtc.ToLocalTime() >= d.AddDays(1)) return "expired";
        }
        return null;
    }

    private static bool LicenseOk()
    {
        if (Cfg("lic", "0") != "1") return true;
        string why = LicenseCheck(DateTime.UtcNow);
        if (why == null) { Log("license ok"); return true; }
        Log("license blocked: " + why);
        try
        {
            string kind = Cfg("afterkind", "msg");
            string after = Cfg("afterurl", "");
            if (why == "device" || why == "offline" || why == "clock")
            {
                string m = why == "device" ? "البرنامج ده مش مسموح يشتغل على الجهاز ده." : why == "clock" ? "ساعة الجهاز اتغيّرت. صحّح التاريخ والوقت." : "محتاج اتصال بالإنترنت للتحقق من الاشتراك.";
                MessageBox.Show(m, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                return false;
            }
            if (kind == "url" && after.Length > 0) { RunWindow(after); return false; }
            if (kind == "html" && Cfg("afterhtml64", "").Length > 0)
            {
                string hp = Path.Combine(root, "expired.html");
                File.WriteAllBytes(hp, Convert.FromBase64String(Cfg("afterhtml64", "")));
                RunWindow("file:///" + hp.Replace('\\', '/'));
                return false;
            }
            string msg = Cfg("aftermsg", "انتهى الاشتراك. تواصل مع المطوّر للتجديد.");
            MessageBox.Show(msg, "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        catch (Exception ex) { Log("license action: " + ex.Message); }
        return false;
    }
}
