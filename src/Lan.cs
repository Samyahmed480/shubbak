using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// LAN mode (optional, set at build time): a small front door on the PC's network address.
// Other devices on the same router open http://<pc-ip>:<port>/ and use the same PHP + database
// that run on this PC. The real PHP/static server keeps listening on loopback only; this proxy
// checks the optional password, serves the info/download page and forwards every request.
internal static partial class BundleProgram
{
    private static TcpListener lanListener;
    private static int lanPort;

    private static int ConfiguredLanPort() { int p = 8080; int.TryParse(Cfg("lanport", "8080"), out p); return p < 1024 || p > 65535 ? 8080 : p; }

    private static bool LanOn() { return Cfg("lan", "0") == "1"; }

    private static string Sha256Hex(string s)
    {
        using (SHA256 h = SHA256.Create())
        {
            byte[] d = h.ComputeHash(Encoding.UTF8.GetBytes(s));
            StringBuilder b = new StringBuilder();
            foreach (byte x in d) b.Append(x.ToString("x2"));
            return b.ToString();
        }
    }

    private static string LanToken() { return Sha256Hex(Cfg("lanhash", "") + "|shubbak-lan"); }

    // Network addresses of this PC, real LAN first. Virtual adapters (VirtualBox host-only, VMware, Hyper-V,
    // WSL, Docker, VPN...) are not reachable from other devices on the router, so they are ranked last and
    // only listed when nothing else exists.
    private sealed class LanAddr { public string Ip, Name; public bool Virt, Gw, Wifi; }

    private static readonly System.Text.RegularExpressions.Regex VirtRx = new System.Text.RegularExpressions.Regex(
        "virtualbox|vmware|hyper-v|vethernet|wsl|docker|vpn|tap-|tap windows|tunnel|host-only|bluetooth|npcap|pseudo|zerotier|hamachi|tailscale|vbox|loopback|miniport|teredo|isatap",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static List<LanAddr> LanAddrs()
    {
        List<LanAddr> all = new List<LanAddr>();
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                IPInterfaceProperties props = ni.GetIPProperties();
                bool gw = false;
                foreach (GatewayIPAddressInformation g in props.GatewayAddresses)
                    if (g.Address != null && g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gw = true;
                bool virt = VirtRx.IsMatch(ni.Name + " " + ni.Description);
                foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    byte[] b = ua.Address.GetAddressBytes();
                    if (b[0] == 169 && b[1] == 254) continue;
                    bool priv = b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                    LanAddr a = new LanAddr();
                    a.Ip = ua.Address.ToString(); a.Name = ni.Name; a.Gw = gw;
                    a.Wifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    a.Virt = virt || (b[0] == 192 && b[1] == 168 && b[2] == 56) || !priv && false;
                    all.Add(a);
                }
            }
        }
        catch (Exception ex) { Log("lan ips: " + ex.Message); }
        all.Sort(delegate (LanAddr x, LanAddr y)
        {
            int kx = (x.Virt ? 4 : 0) + (x.Gw ? 0 : 2) + (x.Wifi ? 0 : 1);
            int ky = (y.Virt ? 4 : 0) + (y.Gw ? 0 : 2) + (y.Wifi ? 0 : 1);
            return kx.CompareTo(ky);
        });
        foreach (LanAddr a in all) Log("lan addr: " + a.Ip + " (" + a.Name + ")" + (a.Virt ? " virtual" : "") + (a.Gw ? " gateway" : ""));
        return all;
    }

    // Main address first, then other real adapters; virtual ones only when nothing else exists.
    private static List<string> LocalIps()
    {
        List<LanAddr> all = LanAddrs();
        List<string> r = new List<string>();
        foreach (LanAddr a in all) if (!a.Virt) r.Add(a.Ip);
        if (r.Count == 0) foreach (LanAddr a in all) r.Add(a.Ip);
        return r;
    }

    private static bool OnlyVirtualAddrs()
    {
        List<LanAddr> all = LanAddrs();
        if (all.Count == 0) return false;
        foreach (LanAddr a in all) if (!a.Virt) return false;
        return true;
    }

    // Windows Firewall: one allow rule for this exe (any port, so the automatic port can change).
    // Needs admin, so it asks first and then shows the normal Windows permission prompt (UAC).
    private static void LanFirewall()
    {
        try
        {
            string exe = Application.ExecutablePath;
            string flag = Path.Combine(root, "lanfw.txt");
            string have = File.Exists(flag) ? File.ReadAllText(flag).Trim() : "";
            if (have == "ok|" + exe || have == "no|" + exe) return;
            DialogResult dr = MessageBox.Show("عشان الأجهزة التانية على الراوتر تقدر تفتح التطبيق، ويندوز لازم يسمح للبرنامج ده بالاتصال من الشبكة (جدار الحماية).\n\nأضيف السماح دلوقتي؟ ويندوز هيطلب موافقتك مرة واحدة.",
                "شبّاك - جدار حماية ويندوز", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            if (dr != DialogResult.Yes) { File.WriteAllText(flag, "no|" + exe); Log("lan firewall: user declined"); return; }
            string name = "Shubbak LAN " + Cfg("id", "app");
            string args = "/c \"netsh advfirewall firewall delete rule name=all program=\"" + exe + "\" & netsh advfirewall firewall add rule name=\"" + name +
                "\" dir=in action=allow program=\"" + exe + "\" enable=yes profile=any protocol=TCP\"";
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", args);
            psi.UseShellExecute = true; psi.Verb = "runas"; psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
            using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
            {
                p.WaitForExit(30000);
                Log("lan firewall rule: exit " + (p.HasExited ? p.ExitCode.ToString() : "timeout"));
                if (p.HasExited && p.ExitCode == 0) File.WriteAllText(flag, "ok|" + exe);
            }
        }
        catch (Exception ex) { Log("lan firewall: " + ex.Message); }
    }

    // Starts the LAN front door. Returns false (and logs) when it cannot; the app itself keeps working locally.
    private static bool StartLan(int internalPort)
    {
        int p = 8080;
        int.TryParse(Cfg("lanport", "8080"), out p);
        if (p < 1024 || p > 65535) p = 8080;
        TcpListener l = null;
        bool autoPort = Cfg("lanauto", "1") != "0";
        for (int i = 0; i < (autoPort ? 50 : 1) && l == null && p + i <= 65535; i++)
        {
            try { l = new TcpListener(IPAddress.Any, p + i); l.Start(128); lanPort = p + i; }
            catch { l = null; }
        }
        if (l == null && autoPort)
        {
            try { l = new TcpListener(IPAddress.Any, 0); l.Start(128); lanPort = ((IPEndPoint)l.LocalEndpoint).Port; }
            catch { l = null; }
        }
        if (l == null)
        {
            Log("lan: no free port from " + p);
            if (!autoPort)
            {
                string em = "ما قدرش يشغّل وضع السيرفر: البورت " + p + " مشغول (برنامج تاني بيستخدمه). غيّر رقم البورت أو شغّل «اختيار تلقائي» وقت الإنشاء.\n\nالبرنامج هيشتغل عادي على الجهاز ده بس.";
                Thread et = new Thread(delegate () { try { System.Windows.Forms.MessageBox.Show(em, "وضع السيرفر", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning, System.Windows.Forms.MessageBoxDefaultButton.Button1, System.Windows.Forms.MessageBoxOptions.RtlReading | System.Windows.Forms.MessageBoxOptions.RightAlign); } catch { } });
                et.SetApartmentState(ApartmentState.STA); et.IsBackground = true; et.Start();
            }
            return false;
        }
        if (lanPort != p) Log("lan: port " + p + " busy, automatically using " + lanPort);
        lanListener = l;
        Log("lan listening on 0.0.0.0:" + lanPort + (Cfg("lanhash", "") != "" ? " (password)" : " (no password)"));
        Thread t = new Thread(delegate ()
        {
            while (!stopping)
            {
                TcpClient c;
                try { c = l.AcceptTcpClient(); } catch { return; }
                ThreadPool.QueueUserWorkItem(delegate (object o)
                {
                    try { LanHandle(c, internalPort); } catch (Exception ex) { Log("lan conn: " + ex.Message); } finally { try { c.Close(); } catch { } }
                });
            }
        });
        t.IsBackground = true;
        t.Start();
        return true;
    }

    private static void LanAnnounce()
    {
        if (lanListener == null) return;
        Thread t = new Thread(delegate ()
        {
            try { LanFirewall(); } catch { }
            List<string> ips = LocalIps();
            string msg;
            if (ips.Count == 0) msg = "وضع الشبكة المحلية شغال على بورت " + lanPort + " بس مفيش اتصال بشبكة (راوتر) دلوقتي. وصّل الجهاز بالراوتر وافتح البرنامج تاني.";
            else
            {
                StringBuilder b = new StringBuilder("وضع الشبكة المحلية شغال. باقي الأجهزة (عرض من المتصفح بس) تفتح العنوان ده:\n\nhttp://" + ips[0] + ":" + lanPort + "/\n");
                if (OnlyVirtualAddrs()) b.Append("\nتنبيه: العنوان ده شكله لشبكة افتراضية (VirtualBox أو VMware...) ومش هيفتح من الموبايل. تأكد إن الجهاز متوصل بالراوتر (واي فاي أو كابل).\n");
                if (ips.Count > 1)
                {
                    b.Append("\nلو مفتحش، جرّب عنوان تاني:\n");
                    for (int i = 1; i < ips.Count; i++) b.Append("http://" + ips[i] + ":" + lanPort + "/\n");
                }
                if (lanPort != ConfiguredLanPort()) b.Append("\n(البورت اللي اخترته كان مشغول، فاتختار بورت فاضي لوحده: " + lanPort + ")\n");
                b.Append("\nصفحة فيها العنوان وكود QR:\nhttp://" + ips[0] + ":" + lanPort + "/__shubbak/");
                if (Cfg("lanhash", "") != "") b.Append("\n\n(محتاجين كلمة السر اللي اتحطت وقت الإنشاء)");
                b.Append("\n\nالموبايل لازم يكون على نفس الراوتر (مش بيانات الموبايل). لو الجدار الناري لسه بيمنع، افتح البرنامج وانت ضاغط Ctrl واختار تاني.");
                b.Append("\nسيب البرنامج مفتوح على الجهاز ده طول ما الأجهزة التانية شغالة.\nلتغيير الوضع (سيرفر / لوحده): افتح البرنامج وانت ضاغط Ctrl.");
                msg = b.ToString();
            }
            try { ShowLanWindow(msg, ips.Count > 0 ? "http://" + ips[0] + ":" + lanPort + "/" : null); } catch (Exception ex) { Log("lan window: " + ex.Message); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    private static System.Drawing.Bitmap QrBitmap(string text, int px)
    {
        bool[,] m = QrEnc.Encode(text);
        int n = m.GetLength(0), q = 4, cell = Math.Max(2, px / (n + 2 * q));
        int side = (n + 2 * q) * cell;
        System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(side, side);
        using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.Clear(System.Drawing.Color.White);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                if (m[y, x]) g.FillRectangle(System.Drawing.Brushes.Black, (x + q) * cell, (y + q) * cell, cell, cell);
        }
        return bmp;
    }

    private static void ShowLanWindow(string msg, string qrUrl)
    {
        System.Drawing.Bitmap qr = null;
        if (qrUrl != null) { try { qr = QrBitmap(qrUrl, 230); } catch (Exception ex) { Log("qr: " + ex.Message); } }
        using (Form d = new Form())
        {
            d.Text = "شبّاك - الشبكة المحلية";
            d.RightToLeft = RightToLeft.Yes; d.RightToLeftLayout = true;
            d.StartPosition = FormStartPosition.CenterScreen; d.FormBorderStyle = FormBorderStyle.FixedDialog;
            d.MaximizeBox = false; d.MinimizeBox = false; d.TopMost = true; d.ShowInTaskbar = true;
            d.Font = new System.Drawing.Font("Segoe UI", 9.5f);
            int w = qr != null ? 700 : 470;
            Label l = new Label(); l.Text = msg; l.AutoSize = false; l.TextAlign = System.Drawing.ContentAlignment.TopRight;
            l.SetBounds(12, 12, 446, 400);
            d.Controls.Add(l);
            int h = 430;
            if (qr != null)
            {
                PictureBox pb = new PictureBox(); pb.Image = qr; pb.SizeMode = PictureBoxSizeMode.AutoSize; pb.Location = new System.Drawing.Point(470 + (220 - qr.Width) / 2 + 0, 20);
                d.Controls.Add(pb);
                Label c = new Label(); c.Text = "امسح الكود من كاميرا الموبايل\n(الموبايل على نفس الراوتر)"; c.AutoSize = false; c.TextAlign = System.Drawing.ContentAlignment.TopCenter;
                c.SetBounds(465, 20 + qr.Height + 8, 230, 44); d.Controls.Add(c);
            }
            Button ok = new Button(); ok.Text = "تمام"; ok.SetBounds(w / 2 - 50, h - 44, 100, 30); ok.DialogResult = DialogResult.OK;
            d.Controls.Add(ok); d.AcceptButton = ok;
            d.ClientSize = new System.Drawing.Size(w, h);
            d.ShowDialog();
        }
    }

    private static void LanSend(Stream s, int code, string reason, string ctype, byte[] body, string extraHeaders)
    {
        StringBuilder h = new StringBuilder();
        h.Append("HTTP/1.1 " + code + " " + reason + "\r\n");
        h.Append("Content-Type: " + ctype + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\nCache-Control: no-store\r\n");
        if (extraHeaders != null) h.Append(extraHeaders);
        h.Append("\r\n");
        byte[] hb = Encoding.ASCII.GetBytes(h.ToString());
        s.Write(hb, 0, hb.Length);
        if (body.Length > 0) s.Write(body, 0, body.Length);
        s.Flush();
    }

    private static string LanPage(string title, string inner)
    {
        return "<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>" + title + "</title>" +
            "<style>body{margin:0;background:#07101f;color:#e8eefc;font-family:Tahoma,Segoe UI,Arial,sans-serif;display:flex;justify-content:center;padding:24px}" +
            ".c{max-width:520px;width:100%;background:#0d1a30;border:1px solid #1d3254;border-radius:14px;padding:24px}h1{font-size:20px;margin:0 0 14px}" +
            "a{color:#5db2ff}input{width:100%;box-sizing:border-box;padding:12px;border-radius:8px;border:1px solid #2a4572;background:#0a1426;color:#fff;font-size:16px;margin:8px 0}" +
            "button,.btn{display:inline-block;background:#2ea0ff;color:#04101f;border:0;border-radius:8px;padding:12px 18px;font-size:16px;font-weight:bold;text-decoration:none;cursor:pointer}" +
            ".m{color:#8fa3c7;font-size:13px}.e{color:#ff8a7a}code{direction:ltr;display:inline-block}</style></head><body><div class=\"c\">" + inner + "</div></body></html>";
    }

    private static string HtmlEnc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

    private static string LanLoginPage(bool bad)
    {
        return LanPage("شبّاك", "<h1>الدخول</h1><p class=\"m\">اكتب كلمة السر عشان تفتح التطبيق.</p>" + (bad ? "<p class=\"e\">كلمة السر غلط.</p>" : "") +
            "<form method=\"post\"><input type=\"password\" name=\"shb_pass\" autofocus placeholder=\"كلمة السر\"><button type=\"submit\">دخول</button></form>");
    }

    private static string LanInfoPage(string hostHdr)
    {
        List<string> ips = LocalIps();
        StringBuilder b = new StringBuilder("<h1>التطبيق على الشبكة المحلية</h1><p class=\"m\">افتح العنوان ده في متصفح أي جهاز على نفس الراوتر. كل الأجهزة على نفس البيانات.</p>");
        string first = null;
        foreach (string ip in ips) { string u = "http://" + ip + ":" + lanPort + "/"; if (first == null) { first = u; b.Append("<p><a href=\"" + u + "\"><code>" + u + "</code></a></p>"); } else { if (ips.IndexOf(ip) == 1) b.Append("<p class=\"m\">لو مفتحش، جرّب:</p>"); b.Append("<p><a href=\"" + u + "\"><code>" + u + "</code></a></p>"); } }
        if (first == null) b.Append("<p class=\"e\">مفيش عنوان شبكة متاح دلوقتي.</p>");
        else b.Append("<div id=\"qr\" style=\"background:#fff;padding:10px;border-radius:8px;display:inline-block\"></div><p class=\"m\">امسح الكود من الموبايل (كاميرا الموبايل).</p>" +
            "<script src=\"/__shubbak/qr.js\"></script><script>try{var q=qrcode(0,'M');q.addData(" + "'" + first + "'" + ");q.make();document.getElementById('qr').innerHTML=q.createSvgTag(5,0);}catch(e){}</script>");
        b.Append("<p class=\"m\">الأجهزة دي بتشوف التطبيق من المتصفح بس. التطبيق الكامل شغال على الجهاز الرئيسي. على الموبايل ممكن تضيف الصفحة للشاشة الرئيسية من قائمة المتصفح.</p>");
        return LanPage("شبّاك - الشبكة", b.ToString());
    }

    private static byte[] LanQrJs()
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("qrcode.js"))
            {
                if (s == null) return new byte[0];
                using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
            }
        }
        catch { return new byte[0]; }
    }

    private static int IndexOfHeadEnd(byte[] buf, int len)
    {
        for (int i = 3; i < len; i++)
            if (buf[i] == 10 && buf[i - 1] == 13 && buf[i - 2] == 10 && buf[i - 3] == 13) return i + 1;
        return -1;
    }

    private static void LanHandle(TcpClient c, int internalPort)
    {
        c.ReceiveTimeout = 30000;
        c.SendTimeout = 60000;
        NetworkStream ns = c.GetStream();
        byte[] buf = new byte[65536];
        int len = 0, headEnd = -1;
        while (headEnd < 0 && len < buf.Length)
        {
            int r = ns.Read(buf, len, buf.Length - len);
            if (r <= 0) return;
            len += r;
            headEnd = IndexOfHeadEnd(buf, len);
        }
        if (headEnd < 0) return;
        string head = Encoding.ASCII.GetString(buf, 0, headEnd);
        string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        string[] req = lines[0].Split(' ');
        if (req.Length < 3) return;
        string method = req[0].ToUpperInvariant();
        string target = req[1];
        string path = target;
        int qi = path.IndexOfAny(new[] { '?', '#' });
        if (qi >= 0) path = path.Substring(0, qi);
        string cookie = "", host = "";
        int contentLen = 0;
        foreach (string ln in lines)
        {
            if (ln.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase)) cookie += ln.Substring(7).Trim() + ";";
            else if (ln.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) host = ln.Substring(5).Trim();
            else if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(ln.Substring(15).Trim(), out contentLen);
        }
        string remote = "";
        try { remote = ((IPEndPoint)c.Client.RemoteEndPoint).Address.ToString(); } catch { }

        string hash = Cfg("lanhash", "");
        if (hash != "")
        {
            string token = LanToken();
            bool ok = false;
            foreach (string part in cookie.Split(';'))
            {
                string kv = part.Trim();
                if (kv.StartsWith("shb_lan=", StringComparison.Ordinal) && kv.Substring(8) == token) ok = true;
            }
            if (!ok)
            {
                if (method == "POST" && contentLen > 0 && contentLen <= 4096)
                {
                    int have = len - headEnd;
                    while (have < contentLen && len < buf.Length)
                    {
                        int r = ns.Read(buf, len, buf.Length - len);
                        if (r <= 0) break;
                        len += r; have += r;
                    }
                    string body = Encoding.UTF8.GetString(buf, headEnd, Math.Min(have, contentLen));
                    string pass = null;
                    foreach (string kv in body.Split('&'))
                    {
                        int eq = kv.IndexOf('=');
                        if (eq > 0 && kv.Substring(0, eq) == "shb_pass")
                        {
                            try { pass = Uri.UnescapeDataString(kv.Substring(eq + 1).Replace('+', ' ')); } catch { pass = ""; }
                        }
                    }
                    if (pass != null && string.Equals(Sha256Hex(pass), hash, StringComparison.OrdinalIgnoreCase))
                    {
                        Log("lan login ok from " + remote);
                        LanSend(ns, 303, "See Other", "text/plain", new byte[0], "Location: " + (target.StartsWith("/") ? target : "/") + "\r\nSet-Cookie: shb_lan=" + token + "; Path=/; Max-Age=2592000; HttpOnly\r\n");
                        return;
                    }
                    Log("lan login failed from " + remote);
                    Thread.Sleep(800);
                    LanSend(ns, 401, "Unauthorized", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(LanLoginPage(true)), null);
                    return;
                }
                LanSend(ns, 401, "Unauthorized", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(LanLoginPage(false)), null);
                return;
            }
        }

        if (path == "/__shubbak" || path.StartsWith("/__shubbak/", StringComparison.Ordinal))
        {
            if (path == "/__shubbak/qr.js") { LanSend(ns, 200, "OK", "application/javascript; charset=utf-8", LanQrJs(), null); return; }
            LanSend(ns, 200, "OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(LanInfoPage(host)), null);
            return;
        }

        // forward to the real server on loopback, one request per connection
        using (TcpClient up = new TcpClient())
        {
            try { up.Connect(IPAddress.Loopback, internalPort); }
            catch
            {
                LanSend(ns, 502, "Bad Gateway", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(LanPage("شبّاك", "<h1>السيرفر مش شغال</h1><p class=\"m\">جرّب تاني بعد ثواني.</p>")), null);
                return;
            }
            up.ReceiveTimeout = 0; up.SendTimeout = 60000;
            NetworkStream us = up.GetStream();
            StringBuilder nh = new StringBuilder();
            nh.Append(lines[0] + "\r\n");
            for (int i = 1; i < lines.Length; i++)
            {
                string ln = lines[i];
                if (ln.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase) || ln.StartsWith("Keep-Alive:", StringComparison.OrdinalIgnoreCase) ||
                    ln.StartsWith("Proxy-Connection:", StringComparison.OrdinalIgnoreCase) || ln.StartsWith("X-Forwarded-For:", StringComparison.OrdinalIgnoreCase)) continue;
                nh.Append(ln + "\r\n");
            }
            nh.Append("Connection: close\r\nX-Forwarded-For: " + remote + "\r\n\r\n");
            byte[] hb = Encoding.ASCII.GetBytes(nh.ToString());
            us.Write(hb, 0, hb.Length);
            if (len > headEnd) us.Write(buf, headEnd, len - headEnd);
            Thread pump = new Thread(delegate ()
            {
                try { byte[] b2 = new byte[65536]; int n; while ((n = ns.Read(b2, 0, b2.Length)) > 0) { us.Write(b2, 0, n); us.Flush(); } } catch { }
            });
            pump.IsBackground = true;
            pump.Start();
            try { byte[] b3 = new byte[65536]; int n; while ((n = us.Read(b3, 0, b3.Length)) > 0) { ns.Write(b3, 0, n); ns.Flush(); } } catch { }
            try { up.Close(); } catch { }
        }
    }

    // Startup choice for LAN builds: server mode (other devices view in a browser) or standalone.
    // Remembered in lanmode.txt; hold Ctrl while opening the app (or pass --choose-mode) to choose again.
    private static bool LanChooseMode()
    {
        string f = Path.Combine(root, "lanmode.txt");
        string saved = null;
        try { if (File.Exists(f)) saved = File.ReadAllText(f).Trim(); } catch { }
        bool ask = saved != "server" && saved != "alone";
        try { if ((Control.ModifierKeys & Keys.Control) == Keys.Control) ask = true; } catch { }
        foreach (string a in Environment.GetCommandLineArgs()) if (a == "--choose-mode") ask = true;
        if (!ask) { Log("lan mode (saved): " + saved); return saved == "server"; }
        int pick = 0; bool remember = true;
        using (Form d = new Form())
        {
            d.Text = "شبّاك - وضع التشغيل";
            d.RightToLeft = RightToLeft.Yes; d.RightToLeftLayout = true;
            d.StartPosition = FormStartPosition.CenterScreen; d.FormBorderStyle = FormBorderStyle.FixedDialog;
            d.MaximizeBox = false; d.MinimizeBox = false; d.ClientSize = new System.Drawing.Size(440, 230); d.TopMost = true;
            d.Font = new System.Drawing.Font("Segoe UI", 10f);
            Label l = new Label(); l.Text = "اختار وضع التشغيل:"; l.SetBounds(12, 12, 416, 24); d.Controls.Add(l);
            Button b1 = new Button(); b1.Text = "وضع السيرفر\nالأجهزة التانية على نفس الراوتر تشوف التطبيق من المتصفح"; b1.SetBounds(12, 44, 416, 56);
            Button b2 = new Button(); b2.Text = "وضع لوحده\nالتطبيق على الجهاز ده بس، من غير سيرفر"; b2.SetBounds(12, 108, 416, 56);
            CheckBox cb = new CheckBox(); cb.Text = "افتكر اختياري (Ctrl عند الفتح لتغييره)"; cb.Checked = true; cb.SetBounds(12, 176, 416, 24);
            b1.Click += delegate { pick = 1; d.Close(); };
            b2.Click += delegate { pick = 2; d.Close(); };
            d.Controls.Add(b1); d.Controls.Add(b2); d.Controls.Add(cb);
            d.ShowDialog();
            remember = cb.Checked;
        }
        try { File.Delete(Path.Combine(root, "lanfw.txt")); } catch { }
        if (pick == 0) { Log("lan mode dialog closed, standalone this time"); return false; }
        if (remember) { try { File.WriteAllText(f, pick == 1 ? "server" : "alone"); } catch { } }
        Log("lan mode chosen: " + (pick == 1 ? "server" : "alone") + (remember ? " (saved)" : ""));
        return pick == 1;
    }
}
