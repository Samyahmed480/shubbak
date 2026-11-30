using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

// Old-Windows support: checks the bundled server binaries against the Windows that is
// actually running (so the user sees a clear Arabic message instead of the system's
// "Entry Point Not Found" box), and an embedded browser window for PCs that have no
// Edge/Chrome (Windows 7 and older).
internal static partial class BundleProgram
{
    [DllImport("kernel32.dll")] private static extern uint SetErrorMode(uint mode);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] private static extern IntPtr GetProcAddress(IntPtr h, string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibraryEx(string file, IntPtr h, uint flags);

    // Loader failures must not pop a system dialog (it blocks the child until someone clicks OK;
    // the mode is inherited by the programs we start). We report the problem ourselves.
    internal static void SuppressSystemErrorBoxes()
    {
        try { SetErrorMode(0x0001 | 0x0002 | 0x8000); } catch { }
    }

    private static uint U32(byte[] b, int o) { return BitConverter.ToUInt32(b, o); }
    private static ushort U16(byte[] b, int o) { return BitConverter.ToUInt16(b, o); }

    // Returns null when the program can start here, otherwise an Arabic explanation.
    internal static string CheckBinary(string exe, string what)
    {
        try
        {
            byte[] b = File.ReadAllBytes(exe);
            int pe = (int)U32(b, 0x3C);
            if (U32(b, pe) != 0x4550) return null;
            ushort machine = U16(b, pe + 4);
            bool pe64 = machine == 0x8664;
            if (pe64 && !Environment.Is64BitOperatingSystem)
                return "الجهاز ده ويندوز 32 بت، و" + what + " المدمجة في البرنامج نسخة 64 بت. محتاج نسخة 64 بت من ويندوز.";
            if (pe64 && !Environment.Is64BitProcess) return null; // cannot probe a 64-bit image from here
            int nsec = U16(b, pe + 6);
            int osz = U16(b, pe + 20);
            int opt = pe + 24;
            bool plus = U16(b, opt) == 0x20B;
            int dd = opt + (plus ? 112 : 96);
            uint impRva = U32(b, dd + 8);
            if (impRva == 0) return null;
            int so = opt + osz;
            uint[] va = new uint[nsec], sz = new uint[nsec], ro = new uint[nsec];
            for (int i = 0; i < nsec; i++) { va[i] = U32(b, so + i * 40 + 12); sz[i] = Math.Max(U32(b, so + i * 40 + 8), U32(b, so + i * 40 + 16)); ro[i] = U32(b, so + i * 40 + 20); }
            Func<uint, int> r2o = delegate (uint r) { for (int i = 0; i < nsec; i++) if (r >= va[i] && r < va[i] + sz[i]) return (int)(r - va[i] + ro[i]); return -1; };
            string sys = Environment.SystemDirectory;
            List<string> missingFns = new List<string>();
            bool noUcrt = false;
            for (int d = r2o(impRva); d >= 0 && d + 20 <= b.Length; d += 20)
            {
                uint oft = U32(b, d), nameRva = U32(b, d + 12), ft = U32(b, d + 16);
                if (nameRva == 0) break;
                int no = r2o(nameRva); if (no < 0) break;
                int e = no; while (b[e] != 0) e++;
                string dll = Encoding.ASCII.GetString(b, no, e - no);
                string low = dll.ToLowerInvariant();
                IntPtr h = IntPtr.Zero;
                if (low.StartsWith("api-ms-win-"))
                {
                    h = LoadLibraryEx(dll, IntPtr.Zero, 0);
                    if (h == IntPtr.Zero) { if (low.StartsWith("api-ms-win-crt-")) noUcrt = true; else missingFns.Add(dll); }
                    continue;
                }
                if (!File.Exists(Path.Combine(sys, dll))) continue; // an app-local DLL: not ours to judge
                h = LoadLibraryEx(Path.Combine(sys, dll), IntPtr.Zero, 0);
                if (h == IntPtr.Zero) continue;
                int t = r2o(oft != 0 ? oft : ft); if (t < 0) continue;
                int step = plus ? 8 : 4;
                for (; t + step <= b.Length; t += step)
                {
                    ulong v = plus ? BitConverter.ToUInt64(b, t) : U32(b, t);
                    if (v == 0) break;
                    if ((v >> (step * 8 - 1)) != 0) continue; // by ordinal
                    int io = r2o((uint)v); if (io < 0) continue;
                    int ie = io + 2; while (b[ie] != 0) ie++;
                    string fn = Encoding.ASCII.GetString(b, io + 2, ie - io - 2);
                    if (GetProcAddress(h, fn) == IntPtr.Zero && missingFns.Count < 5) missingFns.Add(dll + "!" + fn);
                }
            }
            if (missingFns.Count > 0)
            {
                Log("compat: " + what + " needs functions this Windows does not have: " + string.Join(", ", missingFns.ToArray()));
                return "نسخة ويندوز على الجهاز ده قديمة على " + what + " المدمجة في البرنامج (الدالة الناقصة: " + missingFns[0] + ").\r\nابني البرنامج تاني من شبّاك واختار PHP 7.4 (نسخة ويندوز 7) عشان يتحط فيه نسخة قاعدة بيانات و PHP متوافقة.";
            }
            if (noUcrt)
            {
                Log("compat: " + what + " needs the Universal C Runtime, which is not installed");
                return "الجهاز ده ناقصه مكتبة Microsoft Visual C++ Redistributable 2015-2019 (أو تحديث Windows KB2999226) اللي " + what + " محتاجاها.\r\nثبّتها من موقع مايكروسوفت (vc_redist.x64.exe) وافتح البرنامج تاني.";
            }
        }
        catch (Exception ex) { Log("compat check failed: " + ex.Message); }
        return null;
    }

    // An exit code that means "Windows refused to load the program".
    internal static string LoaderExitMessage(int rc, string what)
    {
        uint u = unchecked((uint)rc);
        if (u == 0xC0000135 || u == 0xC0000139 || u == 0xC000007B || u == 0xC0000142 || u == 0xC0000005 && false)
        {
            Log("compat: " + what + " exited with loader error 0x" + u.ToString("X8"));
            return "نسخة ويندوز على الجهاز ده مش مدعومة من " + what + " المدمجة في البرنامج (كود الخطأ 0x" + u.ToString("X8") + ").\r\nابني البرنامج تاني واختار PHP 7.4 (ويندوز 7)، أو ثبّت Visual C++ Redistributable 2015-2019.";
        }
        return null;
    }

    private static void SetIeEmulation()
    {
        try
        {
            int major = 0; string svc = "", ver = "";
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Internet Explorer"))
            {
                if (k != null)
                {
                    svc = (k.GetValue("svcVersion") ?? "").ToString(); ver = (k.GetValue("Version") ?? "").ToString();
                    string v = svc.Length > 0 ? svc : ver;
                    int dot = v.IndexOf('.');
                    if (dot > 0) int.TryParse(v.Substring(0, dot), out major);
                }
            }
            int mode = major >= 11 ? 11001 : major == 10 ? 10001 : major == 9 ? 9999 : major == 8 ? 8888 : 7000;
            string name = Path.GetFileName(Application.ExecutablePath);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION"))
                k.SetValue(name, mode, RegistryValueKind.DWord);
            Log("ie: installed IE version " + (svc.Length > 0 ? svc : ver) + " (major " + major + "), emulation set to " + mode + " for " + name + (major > 0 && major < 9 ? " -- IE " + major + " has no modern CSS (flex, rgba, border-radius, webfonts); install IE 11 on this PC" : ""));
            // Old IE on Windows 7 only speaks TLS 1.0 unless TLS 1.1/1.2 are switched on, which makes
            // most https CDNs (fonts, CSS, JS) fail and leaves the page unstyled.
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
            {
                object cur = k.GetValue("SecureProtocols");
                int have = cur is int ? (int)cur : 0;
                int want = have | 0x0A80; // TLS 1.0 + 1.1 + 1.2
                if (have != want) { k.SetValue("SecureProtocols", want, RegistryValueKind.DWord); Log("ie: SecureProtocols " + have + " -> " + want + " (TLS 1.1/1.2 enabled for this user)"); }
                else Log("ie: SecureProtocols already " + have);
            }
        }
        catch (Exception ex) { Log("ie emulation: " + ex.Message); }
    }

    private static int diagLogged;
    private static void LogDocInfo(WebBrowser wb, string url)
    {
        if (diagLogged++ > 12) return;
        string info = "";
        try
        {
            object ua = wb.Document.InvokeScript("eval", new object[] { "navigator.userAgent" });
            object dm = wb.Document.InvokeScript("eval", new object[] { "String(document.documentMode)+' compat='+document.compatMode" });
            object ck = wb.Document.InvokeScript("eval", new object[] { "String(document.cookie.length)" });
            info = " documentMode=" + dm + " cookieChars=" + ck + " UA=" + ua;
        }
        catch (Exception ex) { info = " (script info failed: " + ex.Message + ")"; }
        Log("ie page loaded: " + url + info);
    }

    // PHP facts that explain "wrong password" and blank-page reports: version, password hashes, extensions.
    internal static void PhpDiag(string phpExe, string iniPath)
    {
        string code = "echo PHP_VERSION,' ',PHP_INT_SIZE*8,'bit; argon2i=',(defined('PASSWORD_ARGON2I')?'yes':'NO'),' argon2id=',(defined('PASSWORD_ARGON2ID')?'yes':'NO'),' bcrypt=',(password_verify('a',password_hash('a',PASSWORD_DEFAULT))?'ok':'FAIL'),'; ext=',implode(',',array_intersect(['mbstring','mysqli','pdo_mysql','openssl','curl','gd','intl','zip','sodium','json'],get_loaded_extensions())),'; session.save_path=',ini_get('session.save_path'),' writable=',(is_writable(ini_get('session.save_path'))?'yes':'NO'),'; default_charset=',ini_get('default_charset');";
        ProcessStartInfo psi = new ProcessStartInfo(phpExe, "-c \"" + iniPath + "\" -r \"" + code.Replace("\"", "\\\"") + "\"");
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        using (Process p = Process.Start(psi))
        {
            string o = p.StandardOutput.ReadToEnd(); string e = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(10000)) { try { p.Kill(); } catch { } }
            Log("php diag: " + o.Trim() + (e.Trim().Length > 0 ? " | stderr: " + e.Trim() : ""));
        }
    }

    // Lists the external hosts the site's pages load from (fonts, CDNs) and tests whether this PC can reach them.
    internal static void ScanExternalAssets(string www)
    {
        if (!Directory.Exists(www)) return;
        System.Threading.Thread t = new System.Threading.Thread(delegate ()
        {
            try
            {
                Dictionary<string, string> hosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                int files = 0;
                System.Text.RegularExpressions.Regex rx = new System.Text.RegularExpressions.Regex(@"(?:src|href|url\(|@import)\s*[=(]?\s*[""']?(https?:)?//([a-z0-9.\-]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                foreach (string f in Directory.GetFiles(www, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".php" && ext != ".html" && ext != ".htm" && ext != ".css" && ext != ".js") continue;
                    if (files++ > 400) break;
                    FileInfo fi = new FileInfo(f); if (fi.Length > 1500000) continue;
                    string txt = File.ReadAllText(f);
                    foreach (System.Text.RegularExpressions.Match m in rx.Matches(txt))
                    {
                        string h = m.Groups[2].Value;
                        if (h == "127.0.0.1" || h == "localhost" || h.IndexOf('.') < 0 || hosts.ContainsKey(h)) continue;
                        hosts[h] = Path.GetFileName(f);
                    }
                }
                if (hosts.Count == 0) { Log("assets: no external hosts found in the site's files (scanned " + files + " files)"); return; }
                int n = 0;
                foreach (KeyValuePair<string, string> kv in hosts)
                {
                    if (n++ >= 6) break;
                    string res;
                    try
                    {
                        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)(192 | 768 | 3072);
                        System.Net.HttpWebRequest rq = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://" + kv.Key + "/");
                        rq.Method = "HEAD"; rq.Timeout = 6000; rq.UserAgent = "Shubbak";
                        using (System.Net.WebResponse rs = rq.GetResponse()) res = "reachable over https (.NET TLS)";
                    }
                    catch (System.Net.WebException wex) { res = wex.Response != null ? "reachable (HTTP " + (int)((System.Net.HttpWebResponse)wex.Response).StatusCode + ")" : "NOT reachable: " + wex.Status + " " + wex.Message; }
                    catch (Exception ex) { res = "NOT reachable: " + ex.Message; }
                    Log("assets: site uses " + kv.Key + " (e.g. in " + kv.Value + ") -> " + res);
                }
            }
            catch (Exception ex) { Log("asset scan failed: " + ex.Message); }
        });
        t.IsBackground = true; t.Start();
    }

    // The window used when no Chromium browser exists: the Windows built-in IE engine.
    internal static void RunIeWindow(string url)
    {
        SetIeEmulation();
        using (Form f = new Form())
        {
            f.Text = "شبّاك";
            try { f.Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath); } catch { }
            f.StartPosition = FormStartPosition.CenterScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            f.Size = new Size(Math.Min(1280, wa.Width - 60), Math.Min(820, wa.Height - 60));
            try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            WebBrowser wb = new WebBrowser();
            wb.Dock = DockStyle.Fill;
            wb.ScriptErrorsSuppressed = true;
            wb.AllowWebBrowserDrop = false;
            f.Controls.Add(wb);
            wb.DocumentCompleted += delegate (object so, WebBrowserDocumentCompletedEventArgs ea) { try { LogDocInfo(wb, ea.Url.ToString()); } catch { } };
            wb.Navigate(url);
            Log("window via embedded IE engine");
            f.ShowDialog();
        }
    }

    // ---- database diagnostics: what the launcher knows about mysqld, written to launcher.log ----
    private static int SafePid(Process p) { try { return p.Id; } catch { return 0; } }

    private static string ReadDbErrorTail(int lines)
    {
        try
        {
            string f = Path.Combine(root, "mysql-error.log");
            if (!File.Exists(f)) return "(no mysql-error.log)";
            string[] all;
            using (FileStream fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader r = new StreamReader(fs, Encoding.UTF8)) all = r.ReadToEnd().Split('\n');
            int from = Math.Max(0, all.Length - lines);
            return string.Join("\n", all, from, all.Length - from).Trim();
        }
        catch (Exception ex) { return "(cannot read mysql-error.log: " + ex.Message + ")"; }
    }

    internal static void LogDbTail(string why)
    {
        int code = 0; bool exited = false;
        try { exited = dbProc != null && dbProc.HasExited; if (exited) code = dbProc.ExitCode; } catch { }
        Log(why + (exited ? " (mysqld exited, code 0x" + unchecked((uint)code).ToString("X8") + ")" : " (mysqld still running)") + ". mysql-error.log tail:\n" + ReadDbErrorTail(25));
    }

    internal static string LastDbErrorLine()
    {
        try
        {
            string t = ReadDbErrorTail(40);
            string[] ls = t.Split('\n');
            for (int i = ls.Length - 1; i >= 0; i--) if (ls[i].IndexOf("[ERROR]", StringComparison.OrdinalIgnoreCase) >= 0 || ls[i].IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) return "\r\n" + ls[i].Trim();
        }
        catch { }
        return "";
    }

    private static bool Listening(int port)
    {
        try { using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient()) { c.Connect(System.Net.IPAddress.Loopback, port); return true; } }
        catch { return false; }
    }

    // After the site is up: records which ports answer, so "connection refused" reports can be explained.
    internal static void ProbeDb()
    {
        try
        {
            Log("probe: db port " + dbPort + (Listening(dbPort) ? " answers" : " REFUSES") + "; port 3306 " + (Listening(3306) ? "answers" : "refuses") +
                "; the site's PHP uses mysqli.default_port=" + dbPort + " (PDO code without an explicit port uses 3306)");
        }
        catch { }
    }

    // Keeps the database alive: if mysqld exits while the app runs, log why and start it once more.
    internal static void StartDbWatchdog()
    {
        System.Threading.Thread t = new System.Threading.Thread(delegate ()
        {
            int restarts = 0;
            while (!stopping)
            {
                System.Threading.Thread.Sleep(2500);
                try
                {
                    if (stopping || dbProc == null || !dbProc.HasExited) continue;
                    LogDbTail("db exited while the app was running");
                    if (restarts >= 2) { Log("db restart limit reached"); return; }
                    restarts++;
                    Log("db restart " + restarts);
                    dbProc = Start(dbServer, dbArgs, dbBin, false);
                    Log(WaitPort(dbPort, dbProc, 60) ? "db is back on port " + dbPort : "db did not come back");
                }
                catch (Exception ex) { Log("db watchdog: " + ex.Message); }
            }
        });
        t.IsBackground = true;
        t.Start();
    }
}
