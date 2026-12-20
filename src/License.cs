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
// trial=1 trialdays=14 trialdev=<name> trialphone=<number> trialmsg=<message>
// trialwelcome=<text> trialwelcomesecs=5 trialvideo=<url>  welcome card and its demo-video QR
//   (the QR is drawn only when trialvideo is set)
// trialwelcomemode=once|always  the welcome card once, or on every open; on the opens that
//   skip it a small strip shows how many days are left
// trialwa=<digits> trialwamsg=<text>  the WhatsApp call on the ended screen
// bkfolder=<dir> bktime=HH:mm  optional presets for the daily backup
//   a trial build: no Hardware ID, the clock starts at the first open, and when the days
//   run out the app shows trialmsg with the developer's name and number from step 6.
// afterkind=url|html|msg afterurl=... aftermsg=... afterhtml64=<base64>
internal static partial class BundleProgram
{
    // Hardware fingerprint of this machine: disk + motherboard serial (shared/Hwid.cs).
    // "" when the machine reports no usable serial; an unreadable machine is treated as
    // unknown, never as a mismatch, so it can never lock a paying customer out.
    // True when this run is the very first open of a trial build: the welcome screen is
    // shown once, right after the licence check passes.
    internal static bool FirstOpen;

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

    // ---- trial builds ------------------------------------------------------------
    // A trial is not tied to any machine: the clock starts the first time the app opens.
    // The first-open stamp is mirrored in four places (the file next to the app, two
    // per-user folders and the registry), and the earliest one found anywhere wins, so
    // deleting one file does not restart the count.
    private static string StateId()
    {
        string id = Cfg("stateid", "");
        if (id.Length > 0) return id;
        try
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(
                    Cfg("lichwid", "") + "|" + Cfg("licexp", "") + "|" + Cfg("licdays", "") + "|" +
                    Cfg("licdate", "") + "|" + Cfg("trialdays", "") + "|" + Cfg("trialmsg", "")));
                StringBuilder b = new StringBuilder();
                for (int i = 0; i < 6; i++) b.Append(h[i].ToString("x2"));
                return b.ToString();
            }
        }
        catch { return "shubbak"; }
    }

    private static List<string> MirrorPaths()
    {
        List<string> paths = new List<string>();
        try { string a = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); if (a.Length > 0) paths.Add(Path.Combine(Path.Combine(a, "Shubbak"), StateId() + ".dat")); } catch { }
        try { string a = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); if (a.Length > 0) paths.Add(Path.Combine(Path.Combine(a, "Shubbak"), StateId() + ".dat")); } catch { }
        return paths;
    }

    private static long RegFirst()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Shubbak\" + StateId()))
            {
                if (k == null) return 0;
                object v = k.GetValue("first");
                return v == null ? 0 : Convert.ToInt64(v);
            }
        }
        catch { return 0; }
    }

    private static void RegFirstSet(long ticks)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Shubbak\" + StateId()))
                if (k != null) k.SetValue("first", ticks, RegistryValueKind.QWord);
        }
        catch { }
    }

    // The first open ever seen on this machine, recorded everywhere when it is new.
    private static long FirstRun(string sp, Dictionary<string, string> st, long now, out bool isNew)
    {
        long first = Tk(st, "first");
        foreach (string p in MirrorPaths())
        {
            long v = Tk(LoadState(p), "first");
            if (v > 0 && (first == 0 || v < first)) first = v;
        }
        long r = RegFirst();
        if (r > 0 && (first == 0 || r < first)) first = r;
        isNew = first == 0;
        if (first == 0) first = now;
        st["first"] = first.ToString();
        SaveState(sp, st);
        foreach (string p in MirrorPaths())
        {
            Dictionary<string, string> d = LoadState(p);
            d["first"] = first.ToString();
            SaveState(p, d);
        }
        RegFirstSet(first);
        return first;
    }

    // Refuses a clock that was put back: the last open is remembered in the main file.
    private static string Clock(string sp, Dictionary<string, string> st, long now)
    {
        long last = Tk(st, "last");
        if (last > 0 && now < last - TimeSpan.FromMinutes(10).Ticks) { SaveState(sp, st); return "clock"; }
        if (now > last) { st["last"] = now.ToString(); SaveState(sp, st); }
        return null;
    }

    // null = allowed, otherwise a short reason: expired | clock | device | trial
    internal static string LicenseCheck(DateTime nowUtc)
    {
        string sp = Path.Combine(root, "lic.dat");
        Dictionary<string, string> st = LoadState(sp);
        long now = nowUtc.Ticks;
        string hwid = Hwid();

        // Trial build: no Hardware ID at all, only the days counted from the first open.
        if (Cfg("trial", "0") == "1")
        {
            bool firstOpen;
            long tf = FirstRun(sp, st, now, out firstOpen);
            FirstOpen = firstOpen;
            string ck = Clock(sp, st, now);
            if (ck != null) return ck;
            int tdays = 14;
            int.TryParse(Cfg("trialdays", "14"), out tdays);
            if (tdays > 0 && now > tf + TimeSpan.FromDays(tdays).Ticks) return "trial";
            return null;
        }
        // Fully offline: the Hardware ID the builder wrote into the app is the rule
        List<string> want = WantHwids();
        if (want.Count > 0)
        {
            // Any registered machine opens the app. A machine whose fingerprint cannot be
            // read is NOT waved through: an unreadable machine is exactly what a copied
            // build runs on, so it is a mismatch like any other unknown device.
            if (!want.Contains(Fingerprint.Normalize(hwid))) return "device";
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
                Label help = new Label { Text = phone.Length > 0 ? "رقم الدعم: " + phone + " — ابعت بصمة الجهاز دي للمطوّر." : "ابعت بصمة الجهاز دي للمطوّر.", AutoSize = false, Bounds = new System.Drawing.Rectangle(18, 146, 484, 22), ForeColor = System.Drawing.Color.FromArgb(122, 200, 255), TextAlign = System.Drawing.ContentAlignment.TopRight };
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

    // Everything the customer reads on the trial screens, straight from the builder's step 6.
    // An empty field falls back to a sensible default, so a blank page never shows a blank screen.
    private static Shubbak.Design.TrialCopy TrialCfg()
    {
        Shubbak.Design.TrialCopy c = new Shubbak.Design.TrialCopy();
        c.WelcomeTitle = Cfg("trialwelcometitle", c.WelcomeTitle);
        c.WelcomeText = Cfg("trialwelcome", "أهلاً بيك. النسخة دي تجريبية — جرّبها براحتك، ولو عجبتك كلّم المطوّر للاشتراك.");
        int secs = 5;
        int.TryParse(Cfg("trialwelcomesecs", "5"), out secs);
        c.WelcomeSeconds = secs;
        c.VideoUrl = Cfg("trialvideo", "");
        c.EndTitle = Cfg("trialendtitle", c.EndTitle);
        c.EndText = Cfg("trialmsg", "انتهت الفترة التجريبية للبرنامج. للاستمرار في الاستخدام كلّم المطوّر.");
        c.DevName = Cfg("trialdev", "");
        c.DevPhone = Cfg("trialphone", "");
        c.DeniedText = Cfg("devicemsg", c.DeniedText);
        c.WhatsApp = Cfg("trialwa", "");
        c.WhatsAppText = Cfg("trialwamsg", c.WhatsAppText);
        return c;
    }

    // First open of a trial: the vendor's welcome title and text, held on screen for the
    // seconds he chose, with the demo-video QR when he set a link.
    private static void ShowTrialWelcome()
    {
        Shubbak.Design.TrialScreen.Welcome(TrialCfg());
    }

    // Whole days left in the trial (-1 when this is not a trial build).
    private static int TrialDaysLeft(DateTime nowUtc)
    {
        if (Cfg("trial", "0") != "1") return -1;
        string sp = Path.Combine(root, "lic.dat");
        Dictionary<string, string> st = LoadState(sp);
        long first = Tk(st, "first");
        foreach (string p in MirrorPaths())
        {
            long v = Tk(LoadState(p), "first");
            if (v > 0 && (first == 0 || v < first)) first = v;
        }
        long r = RegFirst();
        if (r > 0 && (first == 0 || r < first)) first = r;
        if (first == 0) return -1;
        int days = 14;
        int.TryParse(Cfg("trialdays", "14"), out days);
        long left = first + TimeSpan.FromDays(days).Ticks - nowUtc.Ticks;
        if (left <= 0) return 0;
        return (int)(left / TimeSpan.TicksPerDay);
    }

    private static bool LicenseOk()
    {
        if (Cfg("lic", "0") != "1") return true;
        string why = LicenseCheck(DateTime.UtcNow);
        if (why == null)
        {
            Log("license ok");
            bool everyOpen = Cfg("trialwelcomemode", "once") == "always";
            if (FirstOpen || everyOpen) { FirstOpen = false; ShowTrialWelcome(); }
            else
            {
                int left = TrialDaysLeft(DateTime.UtcNow);
                if (left >= 0) Shubbak.Design.TrialScreen.Badge(left, TrialCfg());
            }
            return true;
        }
        Log("license blocked: " + why);
        try
        {
            string kind = Cfg("afterkind", "msg");
            string after = Cfg("afterurl", "");
            if (why == "trial")
            {
                // Title, text, contact and button label all come from the builder's step 6.
                // A locked customer keeps his data: the ended screen can dump the database.
                Shubbak.Design.TrialScreen.Ended(TrialCfg(), Cfg("db", "none") == "maria" ? (Func<string>)BackupDatabase : null);
                return false;
            }
            if (why == "device")
            {
                // The vendor's message, his name and his number; then the app closes.
                Shubbak.Design.TrialScreen.Denied(TrialCfg());
                return false;
            }
            if (why == "offline" || why == "clock")
            {
                string m = why == "clock" ? "ساعة الجهاز اتغيّرت. صحّح التاريخ والوقت." : "محتاج اتصال بالإنترنت للتحقق من الاشتراك.";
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
