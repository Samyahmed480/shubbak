using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO;
public static class T {
  public static int Main(string[] a) {
    // mode template out pkg name verName verCode icon payloadDir keyDir [abis]
    var o = new AndroidOpts { Package = a[2], Name = a[3].StartsWith("@") ? File.ReadAllText(a[3].Substring(1), System.Text.Encoding.UTF8).Trim() : a[3], VersionName = a[4], VersionCode = int.Parse(a[5]) };
    if (a[6] != "-") { var src = Image.FromFile(a[6]); o.IconPng = sz => { using (var bm = new Bitmap(sz, sz)) { using (var g = Graphics.FromImage(bm)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, sz, sz); } using (var ms = new MemoryStream()) { bm.Save(ms, ImageFormat.Png); return ms.ToArray(); } } }; }
    if (a[7] != "-") { string root = Path.GetFullPath(a[7]); foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) o.Payload[(Environment.GetEnvironmentVariable("PFX") ?? "") + f.Substring(root.Length + 1)] = File.ReadAllBytes(f); }
    foreach (var r in (a.Length > 10 ? a[10] : "site/").Split(',')) o.RemovePrefixes.Add(r);
    if (a.Length > 11) o.Abis = new List<string>(a[11].Split(','));
    var key = AndroidPack.LoadOrCreateKey(Path.Combine(a[8], "k"), a[2]);
    if (a[0] == "apk") AndroidPack.BuildApk(a[1], a[9], o, key); else AndroidPack.BuildAab(a[1], a[9], o, key);
    Console.WriteLine("OK " + new FileInfo(a[9]).Length); return 0; } }
