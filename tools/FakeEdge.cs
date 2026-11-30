using System; using System.Diagnostics; using System.Drawing; using System.IO; using System.Net; using System.Text; using System.Windows.Forms;
// Test stand-in for msedge.exe: --app=URL shows the fetched page text. FAKE_HANDOFF=1 mimics Chromium handing the window to a second process and exiting.
static class FakeEdge { [STAThread] static void Main(string[] a) {
  string url = "", prof = ""; bool child = false;
  foreach (string s in a) { if (s.StartsWith("--app=")) url = s.Substring(6).Trim('"'); if (s.StartsWith("--user-data-dir=")) prof = s.Substring(16).Trim('"'); if (s == "--child") child = true; }
  if (Environment.GetEnvironmentVariable("FAKE_HANDOFF") == "1" && !child) {
    Process.Start(Process.GetCurrentProcess().MainModule.FileName, "--app=\"" + url + "\" --user-data-dir=\"" + prof + "\" --child"); return; }
  Directory.CreateDirectory(prof);
  FileStream lk = null; try { lk = new FileStream(Path.Combine(prof, "lockfile"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); } catch { }
  Form f = new Form(); f.Text = "FakeEdge " + url; f.Width = 900; f.Height = 500; f.RightToLeft = RightToLeft.Yes;
  Label l = new Label(); l.Dock = DockStyle.Fill; l.Font = new Font("Tahoma", 14); f.Controls.Add(l);
  Timer t = new Timer(); t.Interval = 700; t.Tick += delegate { try { using (WebClient w = new WebClient()) { w.Encoding = Encoding.UTF8; string b = w.DownloadString(url); if (b.Length > 900) b = b.Substring(0, 900); l.Text = "[" + DateTime.Now.ToString("T") + "] " + System.Text.RegularExpressions.Regex.Replace(b, "<style.*?</style>|<[^>]+>", " "); } } catch (Exception e) { l.Text = "ERR_CONNECTION_REFUSED " + url; } };
  t.Start(); Application.Run(f); if (lk != null) lk.Dispose(); } }
