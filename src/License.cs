using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using Shubbak.Hwid;

// Subscription / license gate for bundle apps. Config keys in shubbak.cfg:
// lic=1 licexp=days|date|none licdays=30 licdate=yyyy-MM-dd licbind=0|1
// lichwid=ABCD-1234-EFGH-5678[,WXYZ-....]  one subscription can cover several machines
// afterkind=url|html|msg afterurl=... aftermsg=... afterhtml64=<base64>
internal static partial class BundleProgram
{
    // Hardware fingerprint of this machine: disk + motherboard serial (shared/Hwid.cs).
    // "" when the machine reports no usable serial; an unreadable machine is treated as
    // unknown, never as a mismatch, so it can never lock a paying customer out.
    private static string Hwid()
    {
        try { return HwidWin.Id(); } catch { return ""; }
    }

    // The licensed machines: one ID, or several separated by a comma/semicolon/space.
    private static List<string> WantHwids()
    {
        List<string> ids = new List<string>();
        foreach (string part in (Cfg("lichwid", "") ?? "").Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string n = Fingerprint.Normalize(part);
            if (n.Length > 0 && !ids.Contains(n)) ids.Add(n);
        }
        return ids;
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

    // null = allowed, otherwise a short reason: expired | clock | device
    internal static string LicenseCheck(DateTime nowUtc)
    {
        string sp = Path.Combine(root, "lic.dat");
        Dictionary<string, string> st = LoadState(sp);
        long now = nowUtc.Ticks;
        string hwid = Hwid();
        // Fully offline: the Hardware ID the builder wrote into the app is the rule
        List<string> want = WantHwids();
        if (want.Count > 0)
        {
            // Any registered machine opens the app; a machine that reports no serial is
            // unknown, never a mismatch.
            if (hwid.Length > 0 && !want.Contains(Fingerprint.Normalize(hwid))) return "device";
        }
        else if (Cfg("licbind", "0") == "1")
        {
            // bind to the first machine that runs it (off by default)
            string bound = st.ContainsKey("hwid") ? st["hwid"] : "";
            if (bound.Length == 0) { if (hwid.Length > 0) { st["hwid"] = hwid; SaveState(sp, st); } }
            else if (hwid.Length > 0 && Fingerprint.Normalize(bound) != Fingerprint.Normalize(hwid)) return "device";
        }
        else if (st.ContainsKey("hwid") && hwid.Length > 0 && st["hwid"] != hwid) return "device";

        long first = Tk(st, "first"), last = Tk(st, "last");
        if (first == 0) { first = now; st["first"] = first.ToString(); }
        if (hwid.Length > 0) st["hwid"] = hwid;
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

    // The block dialog: reason, this machine's Hardware ID in a box the customer can
    // select and send, and the support number that is already inside the app.
    private static void ShowBlocked(string message, string hwid)
    {
        string phone = "";
        try { phone = (PhoneBlobValue() ?? "").Trim(); } catch { }
        try
        {
            using (Form f = new Form())
            {
                f.Text = "شبّاك";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.MinimizeBox = false; f.MaximizeBox = false;
                f.RightToLeft = RightToLeft.Yes; f.RightToLeftLayout = true;
                f.BackColor = System.Drawing.Color.FromArgb(5, 14, 27);
                f.ForeColor = System.Drawing.Color.FromArgb(242, 247, 255);
                f.ClientSize = new System.Drawing.Size(520, 240);

                Label m = new Label { Text = message, AutoSize = false, Bounds = new System.Drawing.Rectangle(18, 18, 484, 60), ForeColor = f.ForeColor, TextAlign = System.Drawing.ContentAlignment.TopRight };
                Label cap = new Label { Text = "بصمة الجهاز / Hardware ID", AutoSize = false, Bounds = new System.Drawing.Rectangle(18, 84, 484, 20), ForeColor = System.Drawing.Color.FromArgb(147, 169, 199), TextAlign = System.Drawing.ContentAlignment.TopRight };
                TextBox id = new TextBox { Text = hwid.Length > 0 ? hwid : "تعذّر قراءة البصمة", ReadOnly = true, Bounds = new System.Drawing.Rectangle(18, 108, 484, 30), BackColor = System.Drawing.Color.FromArgb(7, 18, 32), ForeColor = f.ForeColor, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center, Font = new System.Drawing.Font("Consolas", 12f, System.Drawing.FontStyle.Bold) };
                Label help = new Label { Text = phone.Length > 0 ? "ابعت الرقم ده للمطوّر على: " + phone : "ابعت الرقم ده للمطوّر.", AutoSize = false, Bounds = new System.Drawing.Rectangle(18, 146, 484, 22), ForeColor = System.Drawing.Color.FromArgb(122, 200, 255), TextAlign = System.Drawing.ContentAlignment.TopRight };
                Button ok = new Button { Text = "تمام", Bounds = new System.Drawing.Rectangle(210, 184, 100, 32), FlatStyle = FlatStyle.Flat, BackColor = System.Drawing.Color.FromArgb(41, 163, 255), ForeColor = System.Drawing.Color.FromArgb(4, 18, 31) };
                ok.Click += delegate { f.Close(); };

                f.Controls.Add(m); f.Controls.Add(cap); f.Controls.Add(id); f.Controls.Add(help); f.Controls.Add(ok);
                id.SelectAll();
                f.AcceptButton = ok;
                f.ShowDialog();
            }
        }
        catch
        {
            try { MessageBox.Show(message + (hwid.Length > 0 ? "\n\nHardware ID: " + hwid : ""), "شبّاك", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); } catch { }
        }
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
                ShowBlocked(m, Hwid());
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
